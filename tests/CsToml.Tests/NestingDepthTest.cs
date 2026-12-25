using CsToml.Error;
using CsToml.Utility;
using System.Buffers;
using System.Text;

namespace CsToml.Tests;

// Arrays and inline tables are read recursively. Before MaxDepth, a few thousand '[' overflowed
// the stack, which cannot be caught and ends the process (so these tests would end the test run).
public class NestingDepthTest
{
    // Deeper than any stack survived before the limit.
    private const int Deep = 10_000;

    private static string Repeat(string value, int count)
        => string.Concat(Enumerable.Repeat(value, count));

    private static string Key(int count)
        => string.Join('.', Enumerable.Repeat("a", count));

    private static ReadOnlySequence<byte> Split(byte[] bytes)
    {
        const int ChunkSize = 7;
        var first = new ByteSequenceSegment(bytes.AsMemory(0, Math.Min(ChunkSize, bytes.Length)));
        var last = first;
        for (var offset = ChunkSize; offset < bytes.Length; offset += ChunkSize)
        {
            last = last.AddNext(bytes.AsMemory(offset, Math.Min(ChunkSize, bytes.Length - offset)));
        }
        return new ReadOnlySequence<byte>(first, 0, last, last.Length);
    }

    private static void ShouldParse(string toml, CsTomlSerializerOptions? options = null)
    {
        var bytes = Encoding.UTF8.GetBytes(toml);
        CsTomlSerializer.Deserialize<TomlDocument>(bytes.AsSpan(), options);
        CsTomlSerializer.Deserialize<TomlDocument>(Split(bytes), options);
    }

    private static void ShouldFail(string toml, string message, CsTomlSerializerOptions? options = null, long lineNumber = 1)
    {
        var bytes = Encoding.UTF8.GetBytes(toml);
        ShouldBeSingleError(Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(bytes.AsSpan(), options)));
        ShouldBeSingleError(Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Split(bytes), options)));

        void ShouldBeSingleError(CsTomlSerializeException exception)
        {
            var parseException = exception.ParseExceptions!.ShouldHaveSingleItem();
            parseException.LineNumber.ShouldBe(lineNumber);
            parseException.InnerException!.Message.ShouldContain(message);
        }
    }

    // The point is the stack size, not concurrency, so this is a Thread rather than a Task.
    private static void RunOnSmallStack(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception e) { failure = e; }
        }, 256 * 1024);
        thread.Start();
        thread.Join();
        failure.ShouldBeNull();
    }

    [Test]
    [Arguments("[", "]")]
    [Arguments("{a=", "}")]
    [Arguments("[{a=", "}]")]
    public void DeepNesting_IsReportedAsParseError(string open, string close)
    {
        ShouldFail($"x = {Repeat(open, Deep)}", "maximum depth of 64");
        ShouldFail($"x = {Repeat(open, Deep)}1{Repeat(close, Deep)}\n", "maximum depth of 64");
    }

    [Test]
    public void DeepNesting_OnSmallStack_IsReportedAsParseError()
    {
        RunOnSmallStack(() => ShouldFail($"x = {Repeat("[", Deep)}", "maximum depth of 64"));
    }

    [Test]
    public void DeepNesting_WithMaxDepthRaised_StopsBeforeStackOverflow()
    {
        var options = CsTomlSerializerOptions.Default with { MaxDepth = int.MaxValue };

        RunOnSmallStack(() => ShouldFail($"x = {Repeat("[{a=", Deep)}", "remaining stack space", options));
    }

    [Test]
    [Arguments("[", "]", 64)]
    [Arguments("{a=", "}", 64)]
    [Arguments("[{a=", "}]", 32)]
    public void DefaultMaxDepth_Allows64Levels(string open, string close, int count)
    {
        var value = $"{Repeat(open, count)}1{Repeat(close, count)}";

        ShouldParse($"x = {value}\n");
        ShouldFail($"x = [{value}]\n", "maximum depth of 64");
        ShouldFail($"x = {{a={value}}}\n", "maximum depth of 64");
    }

    [Test]
    [Arguments("[{0}]\n", 64)]
    [Arguments("[[{0}]]\n", 64)]
    [Arguments("{0}.b = 1\n", 64)]
    [Arguments("x = {{ {0}.b = 1 }}\n", 63)]
    public void DefaultMaxDepth_LimitsKeyParts(string format, int count)
    {
        ShouldParse(string.Format(format, Key(count)));
        ShouldFail(string.Format(format, Key(count + 1)), "maximum depth of 64");
    }

    [Test]
    [Arguments("a.b = [{ c.d = 1 }]\n", 4, 1)]
    [Arguments("x = { a.b = 1, c.d = [1] }\n", 3, 1)]
    [Arguments("[a.b]\nc.d = [1]\n", 4, 2)]
    [Arguments("[[a.b]]\nc.d = 1\n", 3, 2)]
    [Arguments("[a.b]\n[c]\nd.e.f = 1\n", 3, 3)]
    public void MaxDepth_CountsTablesKeysAndArraysTogether(string toml, int depth, long lastLine)
    {
        ShouldParse(toml, CsTomlSerializerOptions.Default with { MaxDepth = depth });
        ShouldFail(toml, $"maximum depth of {depth - 1}", CsTomlSerializerOptions.Default with { MaxDepth = depth - 1 }, lastLine);
    }

    [Test]
    [Arguments("[a.b.c]\n[a]\nb = 1\n")]
    [Arguments("[[a.b.c]]\n[a]\nb = 1\n")]
    [Arguments("a.b.c = 1\na.b = 1\n")]
    public void TooDeepKey_DoesNotDefineTheRejectedPart(string toml)
    {
        ShouldFail(toml, "maximum depth of 1", CsTomlSerializerOptions.Default with { MaxDepth = 1 });
    }

    [Test]
    [Arguments("[a.b]\n[a.b]\nx = [1]\ny = [[1]]\nb = 1\n")]
    [Arguments("[a.b]\n[[a.b]]\nx = [1]\ny = [[1]]\nb = 1\n")]
    public void InvalidHeader_NextLinesCountFromTheLastValidPart(string toml)
    {
        var options = CsTomlSerializerOptions.Default with { MaxDepth = 2 };

        var exception = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(toml), options));

        exception.ParseExceptions!.Select(e => e.LineNumber).ShouldBe([2L, 4L, 5L]);
    }

    [Test]
    public void DefaultMaxDepth_DocumentCanBeConvertedAndSerialized()
    {
        var toml = string.Concat(Enumerable.Range(1, 64).Select(count => $"[[{Key(count)}]]\n")) + "b = 1\n";
        var document = CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(toml));
        using var serialized = CsTomlSerializer.Serialize(document);

        var table = document.ToDictionary<object, object>();
        var node = CsTomlSerializer.Deserialize<TomlDocument>(serialized.ByteSpan).RootNode;
        for (var i = 0; i < 64; i++)
        {
            table = (IDictionary<object, object>)((IList<object>)table["a"])[0];
            node = node["a"u8][0];
        }

        table["b"].ShouldBe(1L);
        node["b"u8].GetInt64().ShouldBe(1L);
    }

    [Test]
    public void MaxDepth_CanBeChanged()
    {
        var options = CsTomlSerializerOptions.Default with { MaxDepth = 2 };

        CsTomlSerializerOptions.Default.MaxDepth.ShouldBe(64);
        ShouldParse("x = [[1], {a=2}]\n", options);
        ShouldFail("x = [[[1]]]\n", "maximum depth of 2", options);
        ShouldFail("x = {a={a={a=1}}}\n", "maximum depth of 2", options);
        ShouldParse($"x = {Repeat("[", 65)}1{Repeat("]", 65)}\n", CsTomlSerializerOptions.Default with { MaxDepth = 65 });
        Should.Throw<ArgumentOutOfRangeException>(() => CsTomlSerializerOptions.Default with { MaxDepth = 0 });
    }

    [Test]
    public void DeepNesting_IsCollectedWithLineNumber_AndParsingContinues()
    {
        var toml = string.Join('\n',
            "a = 1",
            $"b = {Repeat("[", Deep)}",                     // 2: too deep
            $"c = {Repeat("[", 64)}1{Repeat("]", 64)}",     // 3: still allowed after the error above
            "d = @",                                        // 4: unrelated error
            "e = 2",
            $"[f.{Key(64)}]",                               // 6: too deep
            "[g]",
            "h = @",                                        // 8: unrelated error
            "");

        var exception = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(toml)));

        exception.ParseExceptions!.Select(e => e.LineNumber).ShouldBe([2L, 4L, 6L, 8L]);
        exception.ParseExceptions!.First().InnerException!.Message.ShouldContain("maximum depth of 64");
    }

    [Test]
    public void RealisticNesting_StillParses()
    {
        var toml = """
            matrix = [[[1, 2], [3, 4]], [[5, 6], [7, 8]]]
            points = [{ x = 1, y = { z = [1, 2, { w = "deep" }] } }, { x = 2, y = { z = [] } }]
            """u8.ToArray();

        var document = CsTomlSerializer.Deserialize<TomlDocument>(Split(toml));

        document.RootNode["matrix"u8][1][0][1].GetInt64().ShouldBe(6);
        document.RootNode["points"u8][0]["y"u8]["z"u8][2]["w"u8].GetString().ShouldBe("deep");
    }

    [Test]
    public void DeserializeValueType_DeepNesting_Throws()
    {
        var toml = Encoding.UTF8.GetBytes(Repeat("[", Deep));

        Assert.ThrowsExactly<CsTomlException>(() => CsTomlSerializer.DeserializeValueType<object>(toml)).Message.ShouldContain("maximum depth of 64");
        Assert.ThrowsExactly<CsTomlException>(() => CsTomlSerializer.DeserializeValueType<object>(Split(toml))).Message.ShouldContain("maximum depth of 64");
    }
}

using CsToml.Error;
using CsToml.Utility;
using System.Buffers;
using System.Globalization;
using System.Text;

namespace CsToml.Tests;

public class SegmentationInvarianceTest
{
    private const string FollowedByInvalidLine = "x = @\ny = 01\n";

    private static readonly string[] Contexts = ["x = @\r\n", "x = [@ ,@]\n", FollowedByInvalidLine];

    private static readonly CsTomlSerializerOptions[] Version110 = [Options.TomlSpecVersion110];

    private static readonly CsTomlSerializerOptions[] AllVersions = [Options.TomlSpecVersion110, Options.TomlSpecVersion100];

    private static ReadOnlySequence<byte> CreateSequence(params byte[][] chunks)
    {
        var first = new ByteSequenceSegment(chunks[0]);
        var last = first;
        for (var i = 1; i < chunks.Length; i++)
        {
            last = last.AddNext(chunks[i]);
        }
        return new ReadOnlySequence<byte>(first, 0, last, last.Length);
    }

    private static string ReadDocument(byte[] bytes, ReadOnlySequence<byte>? sequence, CsTomlSerializerOptions options)
    {
        try
        {
            var document = sequence is { } value
                ? CsTomlSerializer.Deserialize<TomlDocument>(value, options)
                : CsTomlSerializer.Deserialize<TomlDocument>(bytes.AsSpan(), options);
            using var result = CsTomlSerializer.Serialize(document, options);
            return $"{document.LineNumber}: {Encoding.UTF8.GetString(result.ByteSpan)}";
        }
        catch (CsTomlSerializeException e)
        {
            if (e.ParseExceptions is not { Count: > 0 } exceptions)
            {
                return e.Message;
            }
            return string.Join('\n', exceptions.Select(x => $"{x.LineNumber}: {Describe(x.InnerException ?? x)}"));
        }
    }

    private static string ReadValue(byte[] bytes, ReadOnlySequence<byte>? sequence, CsTomlSerializerOptions options)
    {
        try
        {
            var value = sequence is { } segments
                ? CsTomlSerializer.DeserializeValueType<object>(segments, options)
                : CsTomlSerializer.DeserializeValueType<object>(bytes.AsSpan(), options);
            return value switch
            {
                double x => $"Double: {BitConverter.DoubleToInt64Bits(x)}",
                DateTime x => $"DateTime: {x:O}",
                DateTimeOffset x => $"DateTimeOffset: {x:O}",
                DateOnly x => $"DateOnly: {x:O}",
                TimeOnly x => $"TimeOnly: {x:O}",
                _ => $"{value.GetType().Name}: {Convert.ToString(value, CultureInfo.InvariantCulture)}",
            };
        }
        catch (CsTomlException e)
        {
            return Describe(e);
        }
    }

    private static string Describe(Exception exception)
        => $"{exception.GetType().Name}: {exception.Message}";

    private static void ShouldBeSame(string actual, string expected, string toml, string segmentation)
    {
        if (actual != expected)
        {
            actual.ShouldBe(expected, $"{toml} {segmentation}");
        }
    }

    private static void ShouldNotDependOnSegmentation(CsTomlSerializerOptions[] specs, string toml, Func<byte[], ReadOnlySequence<byte>?, CsTomlSerializerOptions, string> read)
    {
        var bytes = Encoding.UTF8.GetBytes(toml);
        foreach (var options in specs)
        {
            var expected = read(bytes, null, options);

            ShouldBeSame(read(bytes, new ReadOnlySequence<byte>(bytes), options), expected, toml, "as one segment");
            for (var i = 1; i < bytes.Length; i++)
            {
                ShouldBeSame(read(bytes, CreateSequence(bytes[..i], bytes[i..]), options), expected, toml, $"split at {i}");
            }
            if (bytes.Length > 2)
            {
                ShouldBeSame(read(bytes, CreateSequence(bytes.Select(x => new[] { x }).ToArray()), options), expected, toml, "with one byte per segment");
            }
        }
    }

    private static void ShouldNotDependOnSegmentation(CsTomlSerializerOptions[] specs, params string[] values)
    {
        foreach (var value in values)
        {
            foreach (var context in Contexts)
            {
                ShouldNotDependOnSegmentation(specs, context.Replace("@", value), ReadDocument);
            }
            ShouldNotDependOnSegmentation(specs, value, ReadValue);

            var toml = FollowedByInvalidLine.Replace("@", value);
            Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(toml)))
                .ParseExceptions!.Select(x => x.LineNumber).ShouldContain(2L, toml);
        }
    }

    [Test]
    public void ValidValues()
    {
        ShouldNotDependOnSegmentation(
            Version110,
            "1234", "9223372036854775807", "1_234", "+1234", "-1234", "-9223372036854775808", "-1_234",
            "0", "-0", "0xdead_beef",
            "1.5", "+1.5e3", "1_0.2_5e1_0", "1_0e-1_0_0", "0.5", "-0.0",
            "+inf", "-inf", "+nan", "-nan", "true", "false");
        ShouldNotDependOnSegmentation(
            AllVersions,
            "1979-05-27", "1979-05-27 07:32:00", "1979-05-27T07:32:00.999999-07:00", "1979-05-27 07:32", "12:30:45.5", "07:32");
        ShouldNotDependOnSegmentation(Version110, "x = [1.5,-3]\n", ReadDocument);
    }

    [Test]
    public void InvalidIntegers()
    {
        ShouldNotDependOnSegmentation(
            Version110,
            "1__2", "1_", "+_1", "1a", "+", "12_3-45-67", "9223372036854775808");
    }

    [Test]
    public void InvalidFloats()
    {
        ShouldNotDependOnSegmentation(
            Version110,
            "1.", "1.2_", "1e+", "1.5.2", "12.3-05-27", "-1.2-05-27", "1e2323");
    }

    [Test]
    public void InvalidInfNanAndBooleans()
    {
        ShouldNotDependOnSegmentation(
            Version110,
            "+i", "-n", "i", "n", "inx", "tru", "truex");
    }

    [Test]
    public void InvalidDateTimes()
    {
        ShouldNotDependOnSegmentation(
            AllVersions,
            "1979-05-2", "1979-05-270", "1979-13-27", "1979-05-27 07:32:00x", "07:3", "07:32:0", "12:3", "1.:34", "-1:23", "1979-05-27 99", "07:32:00.5 99", "1979-05-27 \r");
    }

    [Test]
    [Arguments("x = '''\n", 1L)]
    [Arguments("x = '''\r\n", 1L)]
    [Arguments("x = '''a\n", 1L)]
    [Arguments("x = '''a\r\n", 1L)]
    [Arguments("x = '''\na\nb\r\nc\u0001'''\ny = 1\n", 4L)]
    [Arguments("x = '''\r\na\nb\rc'''\ny = 1\n", 3L)]
    public void InvalidMultiLineLiteralStrings(string toml, long line)
    {
        ShouldNotDependOnSegmentation(Version110, toml, ReadDocument);

        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(toml)))
            .ParseExceptions!.Select(x => x.LineNumber).ShouldBe([line]);
    }

    [Test]
    public void UnicodeBareKeys_WithoutEqual()
    {
        const string Toml = "f\nb]\n[a\nb = 1\n=\n";
        ShouldNotDependOnSegmentation([Options.AllowUnicodeInBareKeys], Toml, ReadDocument);

        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(Toml), Options.AllowUnicodeInBareKeys))
            .ParseExceptions!.Select(x => x.LineNumber).ShouldBe([1L, 2L, 3L, 5L]);
    }
}

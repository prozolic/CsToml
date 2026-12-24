
using Utf8StringInterpolation;

namespace CsToml.Tests;

public class StreamTest
{
    private readonly byte[] tomlText;
    private readonly byte[] expectedtomlText;

    public StreamTest()
    {
        tomlText = @"
str = ""value""
int = 123
flt = 3.1415
boolean = true
odt1 = 1979-05-27T07:32:00Z
ldt1 = 1979-05-27T07:32:00
ldt2 = 1979-05-27T00:32:00.999999
ld1 = 1979-05-27
lt1 = 07:32:00

key = ""value""
first.second.third = ""value""
number = 123456
array = [123 , ""456"", true]
inlineTable = { key = 1 , key2 = ""value"" , key3 = [ 123, 456, 789], key4 = { key = ""inlinetable"" }}

[Table.test]
key = ""value""
first.second.third = ""value""
number = 123456

[[arrayOfTables.test]]
key = ""value""
first.second.third = ""value""
number = 123456

[[arrayOfTables.test]]

[[arrayOfTables.test]]
key2 = ""value""
first2.second2.third2 = ""value""
number2 = 123456

"u8.ToArray();

        using var expectedBuffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine(@"str = ""value""");
        writer.AppendLine(@"int = 123");
        writer.AppendLine(@"flt = 3.1415");
        writer.AppendLine(@"boolean = true");
        writer.AppendLine(@"odt1 = 1979-05-27T07:32:00Z");
        writer.AppendLine(@"ldt1 = 1979-05-27T07:32:00");
        writer.AppendLine(@"ldt2 = 1979-05-27T00:32:00.999999");
        writer.AppendLine(@"ld1 = 1979-05-27");
        writer.AppendLine(@"lt1 = 07:32:00");
        writer.AppendLine(@"key = ""value""");
        writer.AppendLine(@"first.second.third = ""value""");
        writer.AppendLine(@"number = 123456");
        writer.AppendLine(@"array = [ 123, ""456"", true ]");
        writer.AppendLine(@"inlineTable = { key = 1, key2 = ""value"", key3 = [ 123, 456, 789 ], key4 = { key = ""inlinetable"" } }");
        writer.AppendLine();
        writer.AppendLine(@"[Table.test]");
        writer.AppendLine(@"key = ""value""");
        writer.AppendLine(@"first.second.third = ""value""");
        writer.AppendLine(@"number = 123456");
        writer.AppendLine();
        writer.AppendLine(@"[arrayOfTables]");
        writer.AppendLine();
        writer.AppendLine(@"[[arrayOfTables.test]]");
        writer.AppendLine(@"key = ""value""");
        writer.AppendLine(@"first.second.third = ""value""");
        writer.AppendLine(@"number = 123456");
        writer.AppendLine();
        writer.AppendLine(@"[[arrayOfTables.test]]");
        writer.AppendLine();
        writer.AppendLine(@"[[arrayOfTables.test]]");
        writer.AppendLine(@"key2 = ""value""");
        writer.AppendLine(@"first2.second2.third2 = ""value""");
        writer.AppendLine(@"number2 = 123456");
        writer.Flush();
        expectedtomlText = expectedBuffer.WrittenSpan.ToArray();
    }

    [Test]
    public void DeserializeMemoryStreamTest()
    {
        var ms = new MemoryStream(tomlText);
        TomlDocument document = CsTomlSerializer.Deserialize<TomlDocument>(ms);

        document!.RootNode["str"u8].GetString().ShouldBe("value");
        document!.RootNode["int"u8].GetInt64().ShouldBe(123);
        document!.RootNode["flt"u8].GetDouble().ShouldBe(3.1415d);
        document!.RootNode["boolean"u8].GetBool().ShouldBeTrue();
        document!.RootNode["odt1"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.Zero));
        document!.RootNode["ldt1"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0));
        document!.RootNode["ldt2"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 0, 32, 0, 999, 999));
        document!.RootNode["ld1"u8].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27));
        document!.RootNode["lt1"u8].GetTimeOnly().ShouldBe(new TimeOnly(7, 32, 0));
        document!.RootNode["key"u8].GetString().ShouldBe("value");
        document!.RootNode["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["number"u8].GetInt64().ShouldBe(123456);
        var arrayValue = document!.RootNode["array"u8]!.GetArray();
        arrayValue.Length.ShouldBe(3);
        arrayValue[0].GetInt64().ShouldBe(123);
        arrayValue[1].GetString().ShouldBe("456");
        arrayValue[2].GetBool().ShouldBeTrue();
        document!.RootNode["inlineTable"u8]["key"u8].GetInt64().ShouldBe(1);
        document!.RootNode["inlineTable"u8]["key2"u8].GetString().ShouldBe("value");
        document!.RootNode["inlineTable"u8]["key3"u8][0].GetInt64().ShouldBe(123);
        document!.RootNode["inlineTable"u8]["key3"u8][1].GetInt64().ShouldBe(456);
        document!.RootNode["inlineTable"u8]["key3"u8][2].GetInt64().ShouldBe(789);
        document!.RootNode["inlineTable"u8]["key4"u8]["key"u8].GetString().ShouldBe("inlinetable");
        document!.RootNode["Table"u8]["test"u8]["key"u8].GetString().ShouldBe("value");
        document!.RootNode["Table"u8]["test"u8]["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["Table"u8]["test"u8]["number"u8].GetInt64().ShouldBe(123456);
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["key"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["number"u8].GetInt64().ShouldBe(123456);
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["key2"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["first2"u8]["second2"u8]["third2"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["number2"u8].GetInt64().ShouldBe(123456);
        // failed
        document!.RootNode["failed"u8].HasValue.ShouldBeFalse();
    }

    [Test]
    public async Task DeserializeAsyncMemoryStreamTest(CancellationToken cancellationToken)
    {
        var ms = new MemoryStream(tomlText);
        TomlDocument document = await CsTomlSerializer.DeserializeAsync<TomlDocument>(ms, cancellationToken: cancellationToken);

        document!.RootNode["str"u8].GetString().ShouldBe("value");
        document!.RootNode["int"u8].GetInt64().ShouldBe(123);
        document!.RootNode["flt"u8].GetDouble().ShouldBe(3.1415d);
        document!.RootNode["boolean"u8].GetBool().ShouldBeTrue();
        document!.RootNode["odt1"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.Zero));
        document!.RootNode["ldt1"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0));
        document!.RootNode["ldt2"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 0, 32, 0, 999, 999));
        document!.RootNode["ld1"u8].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27));
        document!.RootNode["lt1"u8].GetTimeOnly().ShouldBe(new TimeOnly(7, 32, 0));
        document!.RootNode["key"u8].GetString().ShouldBe("value");
        document!.RootNode["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["number"u8].GetInt64().ShouldBe(123456);
        var arrayValue = document!.RootNode["array"u8]!.GetArray();
        arrayValue.Length.ShouldBe(3);
        arrayValue[0].GetInt64().ShouldBe(123);
        arrayValue[1].GetString().ShouldBe("456");
        arrayValue[2].GetBool().ShouldBeTrue();
        document!.RootNode["inlineTable"u8]["key"u8].GetInt64().ShouldBe(1);
        document!.RootNode["inlineTable"u8]["key2"u8].GetString().ShouldBe("value");
        document!.RootNode["inlineTable"u8]["key3"u8][0].GetInt64().ShouldBe(123);
        document!.RootNode["inlineTable"u8]["key3"u8][1].GetInt64().ShouldBe(456);
        document!.RootNode["inlineTable"u8]["key3"u8][2].GetInt64().ShouldBe(789);
        document!.RootNode["inlineTable"u8]["key4"u8]["key"u8].GetString().ShouldBe("inlinetable");
        document!.RootNode["Table"u8]["test"u8]["key"u8].GetString().ShouldBe("value");
        document!.RootNode["Table"u8]["test"u8]["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["Table"u8]["test"u8]["number"u8].GetInt64().ShouldBe(123456);
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["key"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["first"u8]["second"u8]["third"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][0]["number"u8].GetInt64().ShouldBe(123456);
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["key2"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["first2"u8]["second2"u8]["third2"u8].GetString().ShouldBe("value");
        document!.RootNode["arrayOfTables"u8]["test"u8][2]["number2"u8].GetInt64().ShouldBe(123456);
        // failed
        document!.RootNode["failed"u8].HasValue.ShouldBeFalse();
    }

    private static MemoryStream CreatePubliclyVisibleMemoryStream(long position)
        => new("==x\na = 1\n=="u8.ToArray(), 2, 8, writable: false, publiclyVisible: true) { Position = position };

    [Test]
    [Arguments(2L, true, 8L)]
    [Arguments(10L, false, 10L)]
    public void DeserializePubliclyVisibleMemoryStreamTest(long position, bool hasValue, long expectedPosition)
    {
        var ms = CreatePubliclyVisibleMemoryStream(position);
        var document = CsTomlSerializer.Deserialize<TomlDocument>(ms);

        document.RootNode["a"u8].HasValue.ShouldBe(hasValue);
        ms.Position.ShouldBe(expectedPosition);
    }

    [Test]
    [Arguments(2L, true, 8L)]
    [Arguments(10L, false, 10L)]
    public async Task DeserializeAsyncPubliclyVisibleMemoryStreamTest(long position, bool hasValue, long expectedPosition, CancellationToken cancellationToken)
    {
        var ms = CreatePubliclyVisibleMemoryStream(position);
        var document = await CsTomlSerializer.DeserializeAsync<TomlDocument>(ms, cancellationToken: cancellationToken);

        document.RootNode["a"u8].HasValue.ShouldBe(hasValue);
        ms.Position.ShouldBe(expectedPosition);
    }

    private sealed class ChunkedReadStream(byte[] data, int chunkSize) : Stream
    {
        private int position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var length = Math.Min(Math.Min(count, chunkSize), data.Length - position);
            data.AsSpan(position, length).CopyTo(buffer.AsSpan(offset));
            position += length;
            return length;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static Stream CreateLargeTomlStream(int count)
        => new ChunkedReadStream(System.Text.Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(0, count).Select(i => $"key{i:D5} = {i}\n"))), 4000);

    private static void ShouldHaveAllKeys(TomlDocument document, int count)
    {
        for (var i = 0; i < count; i++)
        {
            document.RootNode[$"key{i:D5}"].GetInt64().ShouldBe(i);
        }
    }

    [Test]
    public void DeserializeStreamLargerThanBufferTest()
    {
        const int count = 20000;
        var document = CsTomlSerializer.Deserialize<TomlDocument>(CreateLargeTomlStream(count));
        ShouldHaveAllKeys(document, count);
    }

    [Test]
    public async Task DeserializeAsyncStreamLargerThanBufferTest(CancellationToken cancellationToken)
    {
        const int count = 20000;
        var document = await CsTomlSerializer.DeserializeAsync<TomlDocument>(CreateLargeTomlStream(count), cancellationToken: cancellationToken);
        ShouldHaveAllKeys(document, count);
    }

    [Test]
    public void SerializeMemoryStreamTest()
    {
        TomlDocument document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);

        var ms = new MemoryStream(65536);
        CsTomlSerializer.Serialize(ms, document);

        var buffer = ms.ToArray();

        buffer.ShouldBe(expectedtomlText);
    }

    [Test]
    public async Task SerializeAsyncMemoryStreamTest(CancellationToken cancellationToken)
    {
        TomlDocument document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);

        var ms = new MemoryStream(65536);
        await CsTomlSerializer.SerializeAsync(ms, document, cancellationToken: cancellationToken);

        var buffer = ms.ToArray();
        buffer.ShouldBe(expectedtomlText);
    }

}


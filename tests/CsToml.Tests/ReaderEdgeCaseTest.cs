using CsToml.Error;
using CsToml.Utility;
using CsToml.Values;
using System.Buffers;
using System.Text;

namespace CsToml.Tests;

public class ReaderEdgeCaseTest
{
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

    private static void Parse(byte[] toml, Action<TomlDocument> assert, CsTomlSerializerOptions? options = null)
    {
        assert(CsTomlSerializer.Deserialize<TomlDocument>(toml.AsSpan(), options));
        assert(CsTomlSerializer.Deserialize<TomlDocument>(new ReadOnlySequence<byte>(toml), options));
    }

    private static void Parse(string toml, Action<TomlDocument> assert, CsTomlSerializerOptions? options = null)
        => Parse(Encoding.UTF8.GetBytes(toml), assert, options);

    private static void ShouldFail(byte[] toml, CsTomlSerializerOptions? options = null)
    {
        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(toml.AsSpan(), options));
        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(new ReadOnlySequence<byte>(toml), options));
    }

    private static void ShouldFail(string toml, CsTomlSerializerOptions? options = null)
        => ShouldFail(Encoding.UTF8.GetBytes(toml), options);

    private static void ShouldBeInteger(TomlDocumentNode node, long expected)
    {
        node.Value.ShouldBeAssignableTo<TomlInteger>();
        node.GetInt64().ShouldBe(expected);
    }

    [Test]
    [Arguments("x = +0\r\n")]
    [Arguments("x = -0\r\n")]
    [Arguments("x = +0\r\ny = 1\r\n")]
    [Arguments("x = 0\r\n")]
    public void SignedZero_FollowedByCrLf(string toml)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], 0));
    }

    [Test]
    [Arguments("x = +0\ry = 1\n")]
    [Arguments("x = -0\r")]
    public void SignedZero_FollowedByBareCr_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    [Arguments("x = 123#note\n", 123L)]
    [Arguments("x = 1#see\n", 1L)]
    [Arguments("x = 42#1.5\n", 42L)]
    [Arguments("x = +12#e1\n", 12L)]
    [Arguments("x = -7#E\n", -7L)]
    [Arguments("x = 123 #note\n", 123L)]
    public void Integer_FollowedByComment(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], expected));
    }

    [Test]
    [Arguments("x = [1]#end\n", 1L)]
    [Arguments("x = [12]#e\n", 12L)]
    [Arguments("x = [+12]#e\n", 12L)]
    [Arguments("x = [-3]#.\n", -3L)]
    public void Integer_FollowedByClosingBracketAndComment(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8][0], expected));
    }

    [Test]
    [Arguments("x = {a = 12}#e\n", 12L)]
    [Arguments("x = {a = +12}#e\n", 12L)]
    [Arguments("x = {a = -1}#.\n", -1L)]
    public void Integer_FollowedByClosingBraceAndComment(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8]["a"u8], expected));
    }

    [Test]
    [Arguments("x = 9223372036854775807\n")]
    [Arguments("x = 9223372036854775807")]
    [Arguments("x = 9_223_372_036_854_775_807\n")]
    public void Integer_MaxValue(string toml)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], long.MaxValue));
    }

    [Test]
    [Arguments("x = 9223372036854775808")]
    [Arguments("x = 18446744073709551617\n")]
    [Arguments("x = 18446744073709551616")]
    [Arguments("x = +9223372036854775808")]
    [Arguments("x = -18446744073709551616")]
    [Arguments("x = 1_8446744073709551617\n")]
    public void Integer_Overflow_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    [Arguments("x = 1e2323\n")]
    [Arguments("x = -1.7976931348623159e+308\n")]
    public void Float_Overflow_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    public void NumbersAndDateTimes_SplitAtEveryPosition()
    {
        static void Verify(TomlDocument document)
        {
            var x = document.RootNode["x"u8];
            ShouldBeInteger(x[0], 1234);
            ShouldBeInteger(x[1], 1234);
            x[2].GetDouble().ShouldBe(12.125);
            x[3].GetDouble().ShouldBe(12.5e3);
            x[4].GetDouble().ShouldBe(1234.5);
            x[5].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27));
            x[6].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0));
            x[7].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, 500, TimeSpan.FromHours(9)));
            x[8].GetTimeOnly().ShouldBe(new TimeOnly(12, 30, 45, 500));
            x[9].GetTimeOnly().ShouldBe(new TimeOnly(7, 32));
            ShouldBeInteger(document.RootNode["y"u8], 1234);
        }

        var toml = "x = [1234, 1_234, 12.125, 12.5e3, 1_234.5, 1979-05-27, 1979-05-27 07:32:00, 1979-05-27T07:32:00.5+09:00, 12:30:45.5, 07:32]\ny = 1234"u8.ToArray();
        Parse(toml, Verify);

        for (var i = 1; i < toml.Length; i++)
        {
            Verify(CsTomlSerializer.Deserialize<TomlDocument>(CreateSequence(toml[..i], toml[i..])));
        }
    }

    [Test]
    [Arguments("x = 0#comment\n")]
    [Arguments("x = 0#e\n")]
    [Arguments("x = +0#e\n")]
    [Arguments("x = -0#.\n")]
    [Arguments("x = 0 #comment\n")]
    public void Zero_FollowedByComment(string toml)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], 0));
    }

    [Test]
    [Arguments("x = 1979-05-27 07:32:00# c\n")]
    [Arguments("x = 1979-05-27 07:32:00\t# c\n")]
    [Arguments("x = 1979-05-27 07:32:00 # c\n")]
    [Arguments("x = 1979-05-27 07:32:00\r\n")]
    [Arguments("x = 1979-05-27 07:32:00")]
    public void SpaceDelimitedLocalDateTime_FollowedByTerminator(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0)));
    }

    [Test]
    [Arguments("x = [1979-05-27 07:32:00]\n")]
    [Arguments("x = [1979-05-27 07:32:00, 1979-05-28 07:32:00]\n")]
    [Arguments("x = [ 1979-05-27 07:32:00 ]\n")]
    public void SpaceDelimitedLocalDateTime_InArray(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8][0].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0)));
    }

    [Test]
    [Arguments("x = { d = 1979-05-27 07:32:00}\n")]
    [Arguments("x = { d = 1979-05-27 07:32:00 }\n")]
    [Arguments("x = { d = 1979-05-27 07:32:00, e = 1 }\n")]
    public void SpaceDelimitedLocalDateTime_InInlineTable(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8]["d"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0)));
    }

    [Test]
    [Arguments("x = [1979-05-27 07:32:00Z]\n")]
    [Arguments("x = [1979-05-27 07:32:00+00:00]\n")]
    public void SpaceDelimitedOffsetDateTime_InArray(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8][0].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.Zero)));
    }

    [Test]
    [Arguments("x = 1979-05-27 \n")]
    [Arguments("x = 1979-05-27 \r\n")]
    [Arguments("x = 1979-05-27 ")]
    [Arguments("x = 1979-05-27  # c\n")]
    [Arguments("x = 1979-05-27 # c\n")]
    [Arguments("x = 1979-05-27\t# c\n")]
    public void LocalDate_FollowedByWhiteSpace(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27)));
    }

    [Test]
    [Arguments("x = [1979-05-27 ]\n")]
    [Arguments("x = [1979-05-27 , 1979-05-28]\n")]
    [Arguments("x = [1979-05-27  ]\n")]
    public void LocalDate_FollowedByWhiteSpace_InArray(string toml)
    {
        Parse(toml, document => document.RootNode["x"u8][0].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27)));
    }

    [Test]
    public void SpaceDelimitedLocalDateTime_SplitAcrossSegments()
    {
        var sequence = CreateSequence(
            "x = [1979-05-27 "u8.ToArray(),
            "07:32:00]\ny = [1979-05-27 "u8.ToArray(),
            "]"u8.ToArray());

        var document = CsTomlSerializer.Deserialize<TomlDocument>(sequence);
        document.RootNode["x"u8][0].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0));
        document.RootNode["y"u8][0].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27));
    }

    [Test]
    [Arguments("x = [1.5e-3, 2.5e-3]\n")]
    [Arguments("x = [1.5e-3 , 2.5e-3]\n")]
    [Arguments("x = [1.5E-3,2.5E-3,3.5E-3]\n")]
    public void Float_WithNegativeExponent_InArray(string toml)
    {
        Parse(toml, document =>
        {
            document.RootNode["x"u8][0].GetDouble().ShouldBe(1.5e-3);
            document.RootNode["x"u8][1].GetDouble().ShouldBe(2.5e-3);
        });
    }

    [Test]
    [Arguments("x = 123e-5        \n", 123e-5)]
    [Arguments("x = 1.5e-3\t\t\t\t\t\t\t\t\n", 1.5e-3)]
    public void Float_WithNegativeExponent_FollowedByPadding(string toml, double expected)
    {
        Parse(toml, document => document.RootNode["x"u8].GetDouble().ShouldBe(expected));
    }

    [Test]
    [Arguments("x = { a = 1.5e-3, b = 2 }\n")]
    [Arguments("x = { a = 1.5e-3 , b = 2 }\n")]
    public void Float_WithNegativeExponent_InInlineTable(string toml)
    {
        Parse(toml, document =>
        {
            document.RootNode["x"u8]["a"u8].GetDouble().ShouldBe(1.5e-3);
            document.RootNode["x"u8]["b"u8].GetInt64().ShouldBe(2);
        });
    }

    [Test]
    public void Float_WithNegativeExponent_SplitAcrossSegments()
    {
        var sequence = CreateSequence(
            "x = [1.5e"u8.ToArray(),
            "-3, 2.5e-3]\ny = 1"u8.ToArray());

        var document = CsTomlSerializer.Deserialize<TomlDocument>(sequence);
        document.RootNode["x"u8][0].GetDouble().ShouldBe(1.5e-3);
        document.RootNode["x"u8][1].GetDouble().ShouldBe(2.5e-3);
        document.RootNode["y"u8].GetInt64().ShouldBe(1);
    }

    [Test]
    [Arguments("x = inxinf\n")]
    [Arguments("x = nxxnan\n")]
    [Arguments("x = infinf\n")]
    [Arguments("x = nannan\n")]
    [Arguments("x = [inx, 1]\n")]
    [Arguments("x = ina\n")]
    public void InfOrNan_Misspelled_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    public void InfOrNan_SplitAcrossSegments()
    {
        var document = CsTomlSerializer.Deserialize<TomlDocument>(CreateSequence(
            "a = in"u8.ToArray(),
            "f\nb = n"u8.ToArray(),
            "an\nc = -i"u8.ToArray(),
            "nf\n"u8.ToArray()));

        document.RootNode["a"u8].GetDouble().ShouldBe(double.PositiveInfinity);
        double.IsNaN(document.RootNode["b"u8].GetDouble()).ShouldBeTrue();
        document.RootNode["c"u8].GetDouble().ShouldBe(double.NegativeInfinity);

        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(CreateSequence(
            "a = in"u8.ToArray(),
            "xinf\n"u8.ToArray())));
    }

    [Test]
    [Arguments("x = 1985-06-18 17:04:07+12\n")]
    [Arguments("x = 1985-06-18T17:04:07-0\n")]
    [Arguments("x = 1985-06-18T17:04:07+\n")]
    [Arguments("x = 1985-06-18T17:04:07+09:0\n")]
    [Arguments("x = 1985-06-18T17:04:07+09:000\n")]
    [Arguments("x = 1985-06-18T17:04:07.5+09\n")]
    public void OffsetDateTime_MalformedOffset_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion100);
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    [Arguments("x = 1985-06-18T17:04+12\n")]
    [Arguments("x = 1985-06-18T17:04+\n")]
    [Arguments("x = 1985-06-18T17:04+09:0\n")]
    public void OffsetDateTime_SecondsOmitted_MalformedOffset_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    public void OffsetDateTime_WithOffset()
    {
        Parse("x = 1985-06-18T17:04:07+09:00\n", document =>
            document.RootNode["x"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1985, 6, 18, 17, 4, 7, TimeSpan.FromHours(9))));
        Parse("x = 1985-06-18T17:04+09:00\n", document =>
            document.RootNode["x"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1985, 6, 18, 17, 4, 0, TimeSpan.FromHours(9))),
            Options.TomlSpecVersion110);
    }

    [Test]
    [Arguments("x = 1979-05-27T07:32xx\n")]
    [Arguments("x = 1979-05-27T07:32x\n")]
    [Arguments("x = 1979-05-27T07:32:5\n")]
    [Arguments("x = 1979-05-27T07:32xxZ\n")]
    [Arguments("x = 1979-05-27T07:32xZ\n")]
    public void DateTime_SecondsOmitted_TrailingGarbage_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    public void DateTime_SecondsOmitted()
    {
        Parse("x = 1979-05-27T07:32\n", document =>
            document.RootNode["x"u8].GetDateTime().ShouldBe(new DateTime(1979, 5, 27, 7, 32, 0)),
            Options.TomlSpecVersion110);
        Parse("x = 1979-05-27T07:32Z\n", document =>
            document.RootNode["x"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, TimeSpan.Zero)),
            Options.TomlSpecVersion110);
    }

    [Test]
    public void LiteralStringKey_InvalidUtf8_Throws()
    {
        ShouldFail([(byte)'\'', 0xFF, 0xFE, (byte)'\'', (byte)' ', (byte)'=', (byte)' ', (byte)'1', (byte)'\n']);
        ShouldFail([(byte)'a', (byte)'.', (byte)'\'', 0xC3, (byte)'\'', (byte)' ', (byte)'=', (byte)' ', (byte)'1', (byte)'\n']);
        ShouldFail([(byte)'[', (byte)'\'', 0xFF, (byte)'\'', (byte)']', (byte)'\n']);
        ShouldFail([(byte)'[', (byte)'[', (byte)'\'', 0xFF, (byte)'\'', (byte)']', (byte)']', (byte)'\n']);
        ShouldFail([(byte)'x', (byte)'=', (byte)'{', (byte)'\'', 0xFF, (byte)'\'', (byte)'=', (byte)'1', (byte)'}', (byte)'\n']);
    }

    [Test]
    public void LiteralString_InvalidUtf8_Throws()
    {
        ShouldFail([(byte)'"', 0xFF, 0xFE, (byte)'"', (byte)' ', (byte)'=', (byte)' ', (byte)'1', (byte)'\n']);
        ShouldFail([(byte)'x', (byte)' ', (byte)'=', (byte)' ', (byte)'\'', 0xFF, 0xFE, (byte)'\'', (byte)'\n']);
    }

    [Test]
    public void LiteralString_ControlCharacter_Throws()
    {
        for (var ch = 0; ch <= 0x7F; ch++)
        {
            if (ch is 0x09 or (>= 0x20 and < 0x7F))
            {
                continue;
            }

            byte[] toml = [.. "x = 'a"u8, (byte)ch, .. "b'\n"u8];
            Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(toml.AsSpan()), $"0x{ch:X2}");
        }
    }

    [Test]
    [Arguments("x = \"@\"\n")]
    [Arguments("x = \"\"\"@\"\"\"\n")]
    [Arguments("x = '@'\n")]
    [Arguments("x = '''@'''\n")]
    [Arguments("# @\n")]
    [Arguments("\"@\" = 1\n")]
    [Arguments("'@' = 1\n")]
    public void InvalidUtf8_SameErrorAtAnySplit(string template)
    {
        var toml = Encoding.UTF8.GetBytes(template);
        toml[Array.IndexOf(toml, (byte)'@')] = 0xFF;

        var expected = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(toml.AsSpan()))
            .ParseExceptions!.ShouldHaveSingleItem();
        expected.LineNumber.ShouldBe(1L);
        expected.InnerException!.Message.ShouldBe("This byte array contains invalid Unicode code points.");

        for (var i = 1; i < toml.Length; i++)
        {
            var sequence = CreateSequence(toml[..i], toml[i..]);
            var actual = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(sequence))
                .ParseExceptions!.ShouldHaveSingleItem($"split at {i}");

            actual.LineNumber.ShouldBe(expected.LineNumber, $"split at {i}");
            actual.InnerException!.Message.ShouldBe(expected.InnerException!.Message, $"split at {i}");
        }
    }

    [Test]
    public void MultiLineBasicString_LineEndingBackslashInsideCharacter_Throws()
    {
        var bytes = "😀"u8.ToArray();
        byte[] toml = [.. "x = \"\"\""u8, .. bytes[..3], .. "\\\n \t"u8, .. bytes[3..], .. "\"\"\"\n"u8];

        var expected = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(toml.AsSpan()))
            .ParseExceptions!.Select(x => (x.LineNumber, x.InnerException!.Message)).ToArray();
        expected.ShouldBe([(2L, "This byte array contains invalid Unicode code points.")]);

        for (var i = 1; i < toml.Length; i++)
        {
            var sequence = CreateSequence(toml[..i], toml[i..]);
            Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(sequence))
                .ParseExceptions!.Select(x => (x.LineNumber, x.InnerException!.Message)).ShouldBe(expected, $"split at {i}");
        }

        byte[] valid = [.. "x = \"\"\""u8, .. bytes, .. "\\\n"u8, .. bytes, .. "\"\"\"\n"u8];
        CsTomlSerializer.Deserialize<TomlDocument>(valid).RootNode["x"u8].GetString().ShouldBe("😀😀");
    }

    [Test]
    public void LiteralStringKey_ValidUtf8()
    {
        Parse("'日本語' = 1\n", document => document.RootNode["日本語"].GetInt64().ShouldBe(1));
    }

    [Test]
    [Arguments("t = { a.b = # c\n1 }\n")]
    [Arguments("t = { a.b.c = # c\n1 }\n")]
    [Arguments("t = { a.b = # c\n# d\n1 }\n")]
    [Arguments("t = { a = # c\n1 }\n")]
    public void InlineTable_CommentBeforeValue_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion100);
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    public void InlineTable_DottedKey_WithNewlinesAndComments()
    {
        Parse("t = { # c\n a.b = 1, # c\n c.d = 2 # c\n }\n", document =>
        {
            document.RootNode["t"u8]["a"u8]["b"u8].GetInt64().ShouldBe(1);
            document.RootNode["t"u8]["c"u8]["d"u8].GetInt64().ShouldBe(2);
        }, Options.TomlSpecVersion110);
    }

    [Test]
    [Arguments("x = 1_0e-1_0_0\n", 10e-100)]
    [Arguments("x = 1_0E-1_0_0\n", 10e-100)]
    [Arguments("x = 1_0e-1_0_0 # c\n", 10e-100)]
    [Arguments("x = 123e-00005\n", 123e-5)]
    [Arguments("x = 1.5e-00003\n", 1.5e-3)]
    [Arguments("x = 1.0e-10000\n", 0d)]
    public void Float_WithNegativeExponent_AsLongAsLocalDate(string toml, double expected)
    {
        Parse(toml, document => document.RootNode["x"u8].GetDouble().ShouldBe(expected));
    }

    [Test]
    [Arguments("x = [1_0e-1_0_0, 2_0e-1_0_0]\n")]
    [Arguments("x = [1_0e-1_0_0,2_0e-1_0_0]\n")]
    [Arguments("x = [ 1_0E-1_0_0 , 2_0E-1_0_0 ]\n")]
    public void Float_WithNegativeExponent_AsLongAsLocalDate_InArray(string toml)
    {
        Parse(toml, document =>
        {
            document.RootNode["x"u8][0].GetDouble().ShouldBe(10e-100);
            document.RootNode["x"u8][1].GetDouble().ShouldBe(20e-100);
        });
    }

    [Test]
    public void Float_WithNegativeExponent_AsLongAsLocalDate_SplitAcrossSegments()
    {
        var sequence = CreateSequence(
            "x = [1_0e"u8.ToArray(),
            "-1_0_0, 2_0e-1_0_0]\ny = 1"u8.ToArray());

        var document = CsTomlSerializer.Deserialize<TomlDocument>(sequence);
        document.RootNode["x"u8][0].GetDouble().ShouldBe(10e-100);
        document.RootNode["x"u8][1].GetDouble().ShouldBe(20e-100);
        document.RootNode["y"u8].GetInt64().ShouldBe(1);
    }

    [Test]
    [Arguments("x = 1979-05-27T07:32:00.\n")]
    [Arguments("x = 1979-05-27T07:32:00.Z\n")]
    [Arguments("x = 1979-05-27T07:32:00.+09:00\n")]
    [Arguments("x = 07:32:00.\n")]
    public void DateTime_FractionWithoutDigits_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion100);
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    [Arguments("x = 1979-05-27T07:32.\n")]
    [Arguments("x = 1979-05-27T07:32.Z\n")]
    [Arguments("x = 1979-05-27T07:32.+09:00\n")]
    [Arguments("x = 07:32.\n")]
    public void DateTime_SecondsOmitted_FractionWithoutDigits_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    public void OffsetDateTime_WithFractionAndOffset()
    {
        Parse("x = 1979-05-27T07:32:00.5+09:00\n", document =>
            document.RootNode["x"u8].GetDateTimeOffset().ShouldBe(new DateTimeOffset(1979, 5, 27, 7, 32, 0, 500, TimeSpan.FromHours(9))));
    }

    [Test]
    [Arguments("x = 0xFF#comment\n", 255L)]
    [Arguments("x = 0xdead_beef#\n", 0xdeadbeefL)]
    [Arguments("x = 0o17#comment\n", 15L)]
    [Arguments("x = 0o7#\n", 7L)]
    [Arguments("x = 0b101#comment\n", 5L)]
    [Arguments("x = 0b1#", 1L)]
    [Arguments("x = 0xFF #comment\n", 255L)]
    [Arguments("x = 0o17\t#comment\n", 15L)]
    [Arguments("x = 0b101 #comment\n", 5L)]
    public void PrefixedInteger_FollowedByComment(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], expected));
    }

    [Test]
    [Arguments("x = [0x1F#c\n]\n", 31L)]
    [Arguments("x = [0o17#c\n, 2]\n", 15L)]
    [Arguments("x = [ 0b11#c\n ]\n", 3L)]
    public void PrefixedInteger_FollowedByComment_InArray(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8][0], expected));
    }

    [Test]
    public void PrefixedInteger_FollowedByComment_SplitAcrossSegments()
    {
        var sequence = CreateSequence(
            "x = 0xF"u8.ToArray(),
            "F#c\ny = 0o1"u8.ToArray(),
            "7#c\nz = 0b10"u8.ToArray(),
            "#c\n"u8.ToArray());

        var document = CsTomlSerializer.Deserialize<TomlDocument>(sequence);
        ShouldBeInteger(document.RootNode["x"u8], 255);
        ShouldBeInteger(document.RootNode["y"u8], 15);
        ShouldBeInteger(document.RootNode["z"u8], 2);
    }

    [Test]
    [Arguments("x = 0xFF_#c\n")]
    [Arguments("x = 0o17_#c\n")]
    [Arguments("x = 0b11_#c\n")]
    [Arguments("x = 0x#c\n")]
    [Arguments("x = 0o#c\n")]
    [Arguments("x = 0b#c\n")]
    public void PrefixedInteger_Malformed_FollowedByComment_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    [Arguments("x = 0x00000000000000001\n", 1L)]
    [Arguments("x = 0x00000000000000000\n", 0L)]
    [Arguments("x = 0x07FFFFFFFFFFFFFFF\n", long.MaxValue)]
    [Arguments("x = 0x0000_0000_0000_0000_0000_0000_0000_0000_0000_00FF\n", 255L)]
    [Arguments("x = 0o0000000000000000000001\n", 1L)]
    [Arguments("x = 0o0777777777777777777777\n", long.MaxValue)]
    [Arguments("x = 0o0000_0000_0000_0000_0000_0000_0000_0000_0000_0017\n", 15L)]
    [Arguments("x = 0b00000000000000000000000000000000000000000000000000000000000000001\n", 1L)]
    [Arguments("x = 0b00111111111111111111111111111111111111111111111111111111111111111\n", long.MaxValue)]
    [Arguments("x = 0b0000000000000000000000000000000000000000000000000000000000000000000000000101\n", 5L)]
    public void PrefixedInteger_LeadingZeros(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], expected));
    }

    [Test]
    public void PrefixedInteger_LeadingZeros_SplitAcrossSegments()
    {
        var sequence = CreateSequence(
            "x = 0x0000000000"u8.ToArray(),
            "0000000001\ny = 0o00000000000"u8.ToArray(),
            "00000000000017\nz = 0b000000000000000000000000000000000"u8.ToArray(),
            "000000000000000000000000000000000010\n"u8.ToArray());

        var document = CsTomlSerializer.Deserialize<TomlDocument>(sequence);
        ShouldBeInteger(document.RootNode["x"u8], 1);
        ShouldBeInteger(document.RootNode["y"u8], 15);
        ShouldBeInteger(document.RootNode["z"u8], 2);
    }

    [Test]
    [Arguments("x = 0x08000000000000000\n")]
    [Arguments("x = 0x00010000000000000000\n")]
    [Arguments("x = 0o01000000000000000000000\n")]
    [Arguments("x = 0b01000000000000000000000000000000000000000000000000000000000000000\n")]
    public void PrefixedInteger_LeadingZeros_Overflow_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    [Arguments("x = -1234", -1234L)]
    [Arguments("x = -9223372036854775808", long.MinValue)]
    [Arguments("x = -9_223_372_036_854_775_808", long.MinValue)]
    public void SignedInteger_AtEndOfInput(string toml, long expected)
    {
        Parse(toml, document => ShouldBeInteger(document.RootNode["x"u8], expected));
    }

    [Test]
    public void Numbers_FollowedByCrLf()
    {
        static void Verify(TomlDocument document)
        {
            var root = document.RootNode;
            ShouldBeInteger(root["a"u8], 123);
            ShouldBeInteger(root["b"u8], 12);
            root["c"u8].GetDouble().ShouldBe(1.25);
            root["d"u8].Value.ShouldBeAssignableTo<TomlFloat>();
            root["d"u8].GetDouble().ShouldBe(0d);
            double.IsNegative(root["d"u8].GetDouble()).ShouldBeTrue();
            ShouldBeInteger(root["e"u8], 255);
            root["f"u8].GetDateOnly().ShouldBe(new DateOnly(1979, 5, 27));
        }

        Parse("a = 123\r\nb = 1_2\r\nc = 1.25\r\nd = -0E2\r\ne = 0xF_F\r\nf = 1979-05-27\r\n", Verify);
    }

    [Test]
    [Arguments("x = -0\rA\n", "An invalid escape characters 65 were included.")]
    [Arguments("x = +0x1\n", "An invalid escape characters 120 were included.")]
    [Arguments("x = 01\n", "Failed due to incorrect formatting.")]
    [Arguments("x = +01\n", "Failed due to incorrect Integer formatting.")]
    [Arguments("x = +01.0\n", "Failed due to incorrect Float formatting.")]
    [Arguments("x = +_1.0\n", "Underscores are used first.")]
    [Arguments("x = 0x\n", "Failed due to incorrect formatting of hexadecimal integers.")]
    [Arguments("x = 0o8\n", "Failed due to incorrect formatting of octal integers.")]
    [Arguments("x = 0b2\n", "Failed due to incorrect formatting of binary integers.")]
    [Arguments("x = 0o_7\n", "Underscores are used consecutively.")]
    [Arguments("x = 0x1__2\n", "Underscores are used consecutively.")]
    [Arguments("x = 0x1_#c\n", "Underscores are used at the end.")]
    [Arguments("x = 0b12\n", "Escape characters 50 were included.")]
    [Arguments("x = 9223372036854775808\n", "The value set is too large or too small.")]
    [Arguments("x = -9223372036854775809\n", "The value set is too large or too small.")]
    [Arguments("x = 9_223_372_036_854_775_808\n", "The value set is too large or too small.")]
    [Arguments("x = +\n", "Failed to parse to numeric type because it is not syntactically valid.")]
    [Arguments("x = 12:3\r", "Escape characters 13 were included.")]
    [Arguments("x = 12:34:56.7 99\n", "There is a non-newline (or EOF) character after KeyValue.")]
    [Arguments("x = 13e\r-5\n", "Escape characters 13 were included.")]
    [Arguments("x = 1\r:abcdef\nx = 1\n", "Escape characters 13 were included.")]
    public void Number_Invalid_ThrowsWithMessage_SplitAtEveryPosition(string toml, string message)
    {
        static void Verify(Action action, string message)
        {
            var exception = Should.Throw<CsTomlSerializeException>(action);
            exception.ParseExceptions!.ShouldHaveSingleItem().InnerException!.Message.ShouldBe(message);
        }

        var bytes = Encoding.UTF8.GetBytes(toml);
        Verify(() => CsTomlSerializer.Deserialize<TomlDocument>(bytes.AsSpan()), message);

        for (var i = 1; i < bytes.Length; i++)
        {
            var sequence = CreateSequence(bytes[..i], bytes[i..]);
            Verify(() => CsTomlSerializer.Deserialize<TomlDocument>(sequence), message);
        }
    }

    private static string Escape32(string digits) => "\\" + "U" + digits;

    private static void ShouldFailAsBasicString(string content)
    {
        ShouldFail("x = \"" + content + "\"\n");
        ShouldFail("x = \"\"\"" + content + "\"\"\"\n");
        ShouldFail("\"" + content + "\" = 1\n");
    }

    [Test]
    [Arguments("0000004G")]
    [Arguments("0000004g")]
    [Arguments("0000004 ")]
    [Arguments("0000004-")]
    [Arguments("0000004\"")]
    [Arguments("0010FFFZ")]
    public void UnicodeEscape32_NonHexLastDigit_Throws(string digits)
    {
        ShouldFailAsBasicString(Escape32(digits));
    }

    [Test]
    [Arguments("G0000041")]
    [Arguments("0G000041")]
    [Arguments("00G00041")]
    [Arguments("000G0041")]
    [Arguments("0000G041")]
    [Arguments("00000G41")]
    [Arguments("000000G1")]
    public void UnicodeEscape32_NonHexDigit_Throws(string digits)
    {
        ShouldFailAsBasicString(Escape32(digits));
    }

    [Test]
    [Arguments("80000041")]
    [Arguments("90000041")]
    [Arguments("F0000041")]
    [Arguments("FFFFFF41")]
    [Arguments("FFFFFF00")]
    [Arguments("8000007F")]
    [Arguments("FFFFFFFF")]
    [Arguments("7FFFFFFF")]
    [Arguments("00110000")]
    public void UnicodeEscape32_OutOfRange_Throws(string digits)
    {
        ShouldFailAsBasicString(Escape32(digits));
    }

    [Test]
    public void UnicodeEscape32_OutOfRange_FormingValidUtf8_Throws()
    {
        // The low bytes C3 A9 are the UTF-8 encoding of U+00E9, so the UTF-8 validation alone does not reject this.
        ShouldFailAsBasicString(Escape32("FFFFFFC3") + Escape32("FFFFFFA9"));
    }

    [Test]
    [Arguments("00000041")]
    [Arguments("0000007F")]
    [Arguments("00000080")]
    [Arguments("000000e9")]
    [Arguments("000007FF")]
    [Arguments("00000800")]
    [Arguments("0000FFFD")]
    [Arguments("00010000")]
    [Arguments("0001F600")]
    [Arguments("0010FFFF")]
    [Arguments("0010ffff")]
    public void UnicodeEscape32_Valid(string digits)
    {
        var expected = char.ConvertFromUtf32(Convert.ToInt32(digits, 16));

        Parse("x = \"" + Escape32(digits) + "\"\n", document => document.RootNode["x"u8].GetString().ShouldBe(expected));
        Parse("x = \"\"\"" + Escape32(digits) + "\"\"\"\n", document => document.RootNode["x"u8].GetString().ShouldBe(expected));
        Parse("\"" + Escape32(digits) + "\" = 1\n", document => document.RootNode[expected].GetInt64().ShouldBe(1));
    }

    [Test]
    public void UnicodeEscape32_SplitAcrossSegments()
    {
        var invalid = CreateSequence(
            Encoding.UTF8.GetBytes("x = \"" + Escape32("0000")),
            "004G\"\n"u8.ToArray());
        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(invalid));

        var outOfRange = CreateSequence(
            Encoding.UTF8.GetBytes("x = \"" + Escape32("8000")),
            "0041\"\n"u8.ToArray());
        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(outOfRange));

        var valid = CreateSequence(
            Encoding.UTF8.GetBytes("x = \"" + Escape32("0000")),
            "0041\"\n"u8.ToArray());
        CsTomlSerializer.Deserialize<TomlDocument>(valid).RootNode["x"u8].GetString().ShouldBe("A");
    }

    [Test]
    [Arguments("x = []\n", "[]")]
    [Arguments("x = [ ]\n", "[]")]
    [Arguments("x = [\n]\n", "[]")]
    [Arguments("x = [[]]\n", "[[]]")]
    [Arguments("x = [[], [1], []]\n", "[[], [1], []]")]
    [Arguments("x = [1, []]\n", "[1, []]")]
    public void EmptyArray_ToString(string toml, string expected)
    {
        Parse(toml, document =>
        {
            document.RootNode["x"u8].ToString().ShouldBe(expected);
        });
    }

    [Test]
    public void EmptyArray_TryFormat()
    {
        Parse("x = []\n", document =>
        {
            var array = document.RootNode["x"u8].Value;

            Span<char> destination = stackalloc char[2];
            array.TryFormat(destination, out var charsWritten).ShouldBeTrue();
            charsWritten.ShouldBe(2);
            destination.ToString().ShouldBe("[]");

            array.TryFormat(destination[..1], out charsWritten).ShouldBeFalse();
            charsWritten.ShouldBe(0);
            array.TryFormat(Span<char>.Empty, out charsWritten).ShouldBeFalse();
            charsWritten.ShouldBe(0);
        });
    }

    [Test]
    [Arguments("x = \"\"\"\rabc\"\"\"\n")]
    [Arguments("x = \"\"\"\r\"\"\"\n")]
    [Arguments("x = \"\"\"\r\rabc\"\"\"\n")]
    [Arguments("x = '''\rabc'''\n")]
    [Arguments("x = '''\r'''\n")]
    [Arguments("x = '''\r\rabc'''\n")]
    public void MultiLineString_BareCrAfterOpeningDelimiter_Throws(string toml)
    {
        ShouldFail(toml, Options.TomlSpecVersion100);
        ShouldFail(toml, Options.TomlSpecVersion110);
    }

    [Test]
    [Arguments("x = \"\"\"\r\nabc\"\"\"\n", "abc")]
    [Arguments("x = \"\"\"\nabc\"\"\"\n", "abc")]
    [Arguments("x = \"\"\"\r\n\r\nabc\"\"\"\n", "\r\nabc")]
    [Arguments("x = '''\r\nabc'''\n", "abc")]
    [Arguments("x = '''\nabc'''\n", "abc")]
    [Arguments("x = '''\r\n\r\nabc'''\n", "\r\nabc")]
    public void MultiLineString_NewlineAfterOpeningDelimiter_IsTrimmed(string toml, string expected)
    {
        Parse(toml, document => document.RootNode["x"u8].GetString().ShouldBe(expected));
    }

    [Test]
    [Arguments("\"\"\"")]
    [Arguments("'''")]
    public void MultiLineString_NewlineAfterOpeningDelimiter_SplitAcrossSegments(string delimiter)
    {
        var crlf = CreateSequence(
            Encoding.UTF8.GetBytes("x = " + delimiter + "\r"),
            Encoding.UTF8.GetBytes("\nabc" + delimiter + "\n"));
        CsTomlSerializer.Deserialize<TomlDocument>(crlf).RootNode["x"u8].GetString().ShouldBe("abc");

        var bareCr = CreateSequence(
            Encoding.UTF8.GetBytes("x = " + delimiter + "\r"),
            Encoding.UTF8.GetBytes("abc" + delimiter + "\n"));
        Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>(bareCr));
    }

    [Test]
    [Arguments("'' = 1\n\"\" = 2\n")]
    [Arguments("[[x]]\n'a' = 1\n[[x]]\n'a' = 1\n'a' = 2\n")]
    public void DuplicateKey_Throws(string toml)
    {
        ShouldFail(toml);
    }

    [Test]
    public void TableHeader_AfterDottedKeyIntoImplicitTable_Throws()
    {
        ShouldFail("[a.b.c]\n[a]\nb.d = 1\n[a.b]\n");
    }

    [Test]
    public void SubTableHeader_AfterDottedKeysIntoImplicitTable()
    {
        Parse("[a.b.c]\n[a]\nb.d = 1\nb.e = 2\n[a.b.f]\ng = 3\n", document =>
        {
            var b = document.RootNode["a"u8]["b"u8];
            b["d"u8].GetInt64().ShouldBe(1);
            b["e"u8].GetInt64().ShouldBe(2);
            b["f"u8]["g"u8].GetInt64().ShouldBe(3);
        });
    }

    [Test]
    public void Comment_SplitAcrossSegments()
    {
        var document = CsTomlSerializer.Deserialize<TomlDocument>(CreateSequence(
            "# com"u8.ToArray(),
            "ment\r"u8.ToArray(),
            "\nx = 1\n"u8.ToArray()));

        using var serialized = CsTomlSerializer.Serialize(document);
        Encoding.UTF8.GetString(serialized.ByteSpan).ReplaceLineEndings("\n").ShouldBe("# comment\nx = 1\n");
    }
}

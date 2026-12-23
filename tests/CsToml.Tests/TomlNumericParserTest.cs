using CsToml.Utility;
using System.Buffers.Text;
using System.Text;

namespace CsToml.Tests;

public class TomlNumericParserTest
{
    [Test]
    [Arguments("123\n", nameof(NumericParseResult.Done), 123L, 3)]
    [Arguments("123\r\n", nameof(NumericParseResult.Done), 123L, 3)]
    [Arguments("123", nameof(NumericParseResult.EndOfSpan), 123L, 3)]
    [Arguments("9223372036854775807,", nameof(NumericParseResult.Done), long.MaxValue, 19)]
    [Arguments("9223372036854775808 ", nameof(NumericParseResult.Overflow), long.MinValue, 19)]
    [Arguments("123\rx", nameof(NumericParseResult.NotInteger), 123L, 3)]
    [Arguments("12.5", nameof(NumericParseResult.NotInteger), 12L, 2)]
    public void TryParsePartial(string text, string expected, long expectedValue, int expectedBytesConsumed)
    {
        var result = Utf8TomlIntegerParser.TryParsePartial(Encoding.UTF8.GetBytes(text), out var value, out var bytesConsumed);

        result.ToString().ShouldBe(expected);
        value.ShouldBe(expectedValue);
        bytesConsumed.ShouldBe(expectedBytesConsumed);
    }

    [Test]
    [Arguments("-9223372036854775807,", nameof(NumericParseResult.Done), long.MaxValue, 20)]
    [Arguments("+9223372036854775808 ", nameof(NumericParseResult.Overflow), long.MinValue, 20)]
    public void TryParsePartial_WithStart(string text, string expected, long expectedValue, int expectedBytesConsumed)
    {
        var result = Utf8TomlIntegerParser.TryParsePartial(Encoding.UTF8.GetBytes(text), 1, out var value, out var bytesConsumed);

        result.ToString().ShouldBe(expected);
        value.ShouldBe(expectedValue);
        bytesConsumed.ShouldBe(expectedBytesConsumed);
    }

    [Test]
    [Arguments("", nameof(NumericParseResult.NotInteger))]
    [Arguments("+", nameof(NumericParseResult.NotInteger))]
    [Arguments("999999999999999999", nameof(NumericParseResult.Done))]
    [Arguments("9223372036854775807", nameof(NumericParseResult.Done))]
    [Arguments("9223372036854775808", nameof(NumericParseResult.Overflow))]
    [Arguments("-9223372036854775808", nameof(NumericParseResult.Done))]
    [Arguments("-9223372036854775809", nameof(NumericParseResult.Overflow))]
    [Arguments("10000000000000000000", nameof(NumericParseResult.Overflow))]
    public void TryParsePartialWithSign_MatchesUtf8Parser(string text, string expected)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        var succeeded = Utf8Parser.TryParse(bytes, out long expectedValue, out int expectedBytesConsumed);

        var result = Utf8TomlIntegerParser.TryParsePartialWithSign(bytes, out var value, out var bytesConsumed);

        result.ToString().ShouldBe(expected);
        (result == NumericParseResult.Done).ShouldBe(succeeded);
        if (succeeded)
        {
            value.ShouldBe(expectedValue);
            bytesConsumed.ShouldBe(expectedBytesConsumed);
        }
    }
}

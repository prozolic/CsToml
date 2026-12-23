using System.Runtime.CompilerServices;

namespace CsToml.Utility;

internal enum NumericParseResult
{
    Done = 0,
    EndOfSpan = 1,
    NotInteger = 2,
    Overflow = 3,
}

internal static class Utf8TomlIntegerParser
{
    public const int Int64OverflowLength = 19;

    public static NumericParseResult TryParsePartialWithSign(ReadOnlySpan<byte> bytes, out long value, out int bytesConsumed)
    {
        var sign = 1L;
        var signLength = 0;
        if ((uint)bytes.Length > 0)
        {
            if (bytes[0] == TomlCodes.Symbol.PLUS)
            {
                signLength = 1;
            }
            else if (bytes[0] == TomlCodes.Symbol.MINUS)
            {
                sign = -1;
                signLength = 1;
            }
        }

        var maxValue = sign < 0 ? (ulong)long.MaxValue + 1 : (ulong)long.MaxValue;
        var result = TryParseDigits(bytes, signLength, true, maxValue, out var parsedValue, out var consumed);
        value = parsedValue * sign;
        bytesConsumed = consumed;
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NumericParseResult TryParsePartial(ReadOnlySpan<byte> bytes, out long value, out int bytesConsumed)
        => TryParseDigits(bytes, 0, false, (ulong)long.MaxValue, out value, out bytesConsumed);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static NumericParseResult TryParsePartial(ReadOnlySpan<byte> bytes, int start, out long value, out int bytesConsumed)
        => TryParseDigits(bytes, start, false, (ulong)long.MaxValue, out value, out bytesConsumed);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static NumericParseResult TryParseDigits(ReadOnlySpan<byte> bytes, int start, bool isFinalBlock, ulong maxValue, out long value, out int bytesConsumed)
    {
        value = 0;
        bytesConsumed = start;
        while ((uint)bytesConsumed < (uint)bytes.Length)
        {
            var ch = bytes[bytesConsumed];
            var digit = (uint)(ch - TomlCodes.Number.Zero);
            if (digit > 9)
            {
                if (TomlCodes.IsNumericValueEnd(ch))
                {
                    goto END;
                }

                if (ch == TomlCodes.Symbol.CARRIAGE)
                {
                    var next = bytesConsumed + 1;
                    if ((uint)next < (uint)bytes.Length && bytes[next] == TomlCodes.Symbol.LINEFEED)
                    {
                        goto END;
                    }
                }

                return NumericParseResult.NotInteger;
            }

            value = value * 10 + digit;
            bytesConsumed++;
        }

        if (!isFinalBlock)
        {
            return NumericParseResult.EndOfSpan;
        }

    END:
        var digitCount = bytesConsumed - start;
        if ((uint)(digitCount - 1) < Int64OverflowLength - 1)
        {
            return NumericParseResult.Done;
        }

        if (digitCount == Int64OverflowLength && (ulong)value <= maxValue)
        {
            return NumericParseResult.Done;
        }

        if (digitCount == 0)
        {
            return NumericParseResult.NotInteger;
        }

        return NumericParseResult.Overflow;
    }
}

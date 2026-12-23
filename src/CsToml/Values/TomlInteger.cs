using CsToml.Error;
using CsToml.Utility;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace CsToml.Values;

[DebuggerDisplay("{Value}")]
internal abstract partial class TomlInteger : TomlValue
{
    public static readonly TomlInteger Zero = new TomlDefaultInteger(0);

    public long Value { get; init; }

    public override bool HasValue => true;

    public override TomlValueType Type => TomlValueType.Integer;

    private TomlInteger(long value)
    {
        this.Value = value;
    }

    public override bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        if (format.Length == 0 && provider == null)
        {
            return Value.TryFormat(destination, out charsWritten, format, CultureInfo.InvariantCulture);
        }
        return Value.TryFormat(destination, out charsWritten, format, provider);
    }

    public override string ToString(string? format, IFormatProvider? formatProvider)
    {
        if (string.IsNullOrEmpty(format) && formatProvider == null)
        {
            return ToString();
        }
        return Value.ToString(format, formatProvider);
    }

    public override bool TryFormat(Span<byte> utf8Destination, out int bytesWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        if (format.Length == 0 && provider == null)
        {
            return Value.TryFormat(utf8Destination, out bytesWritten, format, CultureInfo.InvariantCulture);
        }
        return Value.TryFormat(utf8Destination, out bytesWritten, format, provider);
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TomlInteger Parse(ReadOnlySpan<byte> bytes)
    {
        var result = Utf8TomlIntegerParser.TryParsePartialWithSign(bytes, out var value, out _);
        if (result == NumericParseResult.Done)
        {
            return Create(value);
        }

        if (result == NumericParseResult.Overflow)
        {
            ExceptionHelper.ThrowOverflowDuringParsingOfNumericTypes();
        }

        ExceptionHelper.ThrowFailedToParseToNumeric();
        return default!;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TomlInteger Create(long value)
    {
        return new TomlDefaultInteger(value);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static ReadOnlySpan<byte> TrimLeadingZeros(ReadOnlySpan<byte> bytes)
    {
        var index = bytes.IndexOfAnyExcept(TomlCodes.Number.Zero);
        return index < 0 ? [] : bytes[index..];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TomlInteger ParseBinary(ReadOnlySpan<byte> bytes)
    {
        return TomlBinaryInteger.Create(bytes);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TomlInteger ParseOctal(ReadOnlySpan<byte> bytes)
    {
        return TomlOctalInteger.Create(bytes);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static TomlInteger ParseHex(ReadOnlySpan<byte> bytes)
    {
        return TomlHexInteger.Create(bytes);
    }

    private sealed class TomlDefaultInteger(long value) : TomlInteger(value)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal override void ToTomlString(ref Utf8TomlDocumentWriter writer)
        {
            writer.WriteInt64(Value);
        }
    }

    private sealed class TomlBinaryInteger(long value) : TomlInteger(value)
    {
        public static TomlBinaryInteger Create(ReadOnlySpan<byte> bytes)
        {
            return new TomlBinaryInteger(ParseBinaryValue(bytes));
        }

        private static long ParseBinaryValue(ReadOnlySpan<byte> bytes)
        {
            bytes = TrimLeadingZeros(bytes);
            var length = bytes.Length;
            if (length > 64) ExceptionHelper.ThrowOverflowCount();

            ulong result = 0;
            // Scalar remainder: left-to-right shift, one bit per digit.
            for (int i = 0; i < length; i++)
            {
                var b = bytes[i];
                if (!TomlCodes.IsBinary(b)) ExceptionHelper.ThrowNumericConversionFailed(b);
                result = (result << 1) | (b & 1u);
            }

            if ((long)result < 0) ExceptionHelper.ThrowOverflowCount();
            return (long)result;
        }

        internal override void ToTomlString(ref Utf8TomlDocumentWriter writer)
        {
            writer.WriteInt64InBinaryFormat(Value);
        }
    }

    private sealed class TomlOctalInteger(long value) : TomlInteger(value)
    {
        public static TomlOctalInteger Create(ReadOnlySpan<byte> bytes)
        {
            return new TomlOctalInteger(ParseOctalValue(bytes));
        }

        private static long ParseOctalValue(ReadOnlySpan<byte> bytes)
        {
            bytes = TrimLeadingZeros(bytes);
            var digits = bytes.Length;
            if (digits == 0) return 0;
            if (digits > 21) ExceptionHelper.ThrowOverflowCount();

            long value = 0;
            int digitsCount = 1;
            long baseValue = 1;
            while (true)
            {
                value += ParseOctalByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 8;

                value += ParseOctalByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 8;

                value += ParseOctalByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 8;

                value += ParseOctalByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 8;
            }

            static long ParseOctalByte(byte utf8Byte)
            {
                if (!TomlCodes.IsOctal(utf8Byte))
                {
                    ExceptionHelper.ThrowNumericConversionFailed(utf8Byte);
                }
                return TomlCodes.Number.ParseDecimal(utf8Byte);
            }

        }

        internal override void ToTomlString(ref Utf8TomlDocumentWriter writer)
        {
            writer.WriteInt64InOctalFormat(Value);
        }
    }

    private sealed class TomlHexInteger(long value) : TomlInteger(value)
    {
        public static TomlHexInteger Create(ReadOnlySpan<byte> bytes)
        {
            return new TomlHexInteger(ParseHexValue(bytes));
        }

        private static long ParseHexValue(ReadOnlySpan<byte> bytes)
        {
            bytes = TrimLeadingZeros(bytes);
            var digits = bytes.Length;
            if (digits == 0) return 0;
            if (digits > 16) ExceptionHelper.ThrowOverflowCount();

            long value = 0;
            int digitsCount = 1;
            long baseValue = 1;
            while (true)
            {
                value += ParseHexByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 16;

                value += ParseHexByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 16;

                value += ParseHexByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 16;

                value += ParseHexByte(bytes[bytes.Length - digitsCount]) * baseValue;
                if (value < 0) ExceptionHelper.ThrowOverflowCount();
                if (digits == digitsCount++) return value;
                baseValue *= 16;
            }

            static long ParseHexByte(byte utf8Byte)
            {
                if (TomlCodes.IsUpperHexAlphabet(utf8Byte))
                {
                    return utf8Byte - 0x37;
                }
                if (TomlCodes.IsLowerHexAlphabet(utf8Byte))
                {
                    return utf8Byte - 0x57;
                }
                if (!TomlCodes.IsNumber(utf8Byte))
                {
                    ExceptionHelper.ThrowNumericConversionFailed(utf8Byte);
                }
                return TomlCodes.Number.ParseDecimal(utf8Byte);
            }

        }

        internal override void ToTomlString(ref Utf8TomlDocumentWriter writer)
        {
            writer.WriteInt64InHexFormat(Value);
        }
    }
}
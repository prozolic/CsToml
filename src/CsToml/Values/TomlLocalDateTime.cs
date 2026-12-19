using CsToml.Error;
using System.Diagnostics;
using System.Globalization;

namespace CsToml.Values;

[DebuggerDisplay("{Value}")]
internal sealed partial class TomlLocalDateTime(DateTime value) : TomlValue
{
    public DateTime Value { get; private set; } = value;

    public override bool HasValue => true;

    public override TomlValueType Type => TomlValueType.LocalDateTime;

    internal override void ToTomlString(ref Utf8TomlDocumentWriter writer)
    {
        writer.WriteDateTime(Value);
    }

    public override bool TryFormat(Span<char> destination, out int charsWritten, ReadOnlySpan<char> format = default, IFormatProvider? provider = null)
    {
        if (format.Length == 0 && provider == null)
        {
            return Value.TryFormat(destination, out charsWritten, "yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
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
            return Value.TryFormat(utf8Destination, out bytesWritten, "yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        }
        return Value.TryFormat(utf8Destination, out bytesWritten, format, provider);
    }

    public override string ToString() => Value.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", CultureInfo.InvariantCulture); // Time zone information ('zzz') is not included.

    public static TomlLocalDateTime Parse(ReadOnlySpan<byte> bytes)
    {
        DateOnly localDate = TomlLocalDate.ParseDateOnly(bytes[..TomlCodes.DateTime.LocalDateFormatLength]);
        TimeOnly localTime = TomlLocalTime.ParseTimeOnly(bytes[(TomlCodes.DateTime.LocalDateFormatLength + 1)..]);
        try
        {
            return new TomlLocalDateTime(new DateTime(localDate, localTime, DateTimeKind.Unspecified));
        }
        catch (ArgumentOutOfRangeException e)
        {
            ExceptionHelper.ThrowArgumentOutOfRangeExceptionWhenCreating<DateTime>(e);
            return default!;
        }
    }

    public static TomlLocalDateTime ParseToOmitSeconds(ReadOnlySpan<byte> bytes)
    {
        DateOnly localDate = TomlLocalDate.ParseDateOnly(bytes[..TomlCodes.DateTime.LocalDateFormatLength]);
        TimeOnly localTime = TomlLocalTime.ParseTimeOnlyToOmitSeconds(bytes[(TomlCodes.DateTime.LocalDateFormatLength + 1)..]);
        try
        {
            return new TomlLocalDateTime(new DateTime(localDate, localTime, DateTimeKind.Unspecified));
        }
        catch (ArgumentOutOfRangeException e)
        {
            ExceptionHelper.ThrowArgumentOutOfRangeExceptionWhenCreating<DateTime>(e);
            return default!;
        }
    }
}

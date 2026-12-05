using System.Buffers.Text;
using System.Globalization;

namespace CsToml.Values;

internal static class TomlKeyConversion
{
    public static bool TryGetInt64(ReadOnlySpan<byte> bytes, out long value)
    {
        return long.TryParse(bytes, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryGetDouble(ReadOnlySpan<byte> bytes, out double value)
    {
        return double.TryParse(bytes, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    public static bool TryGetBool(ReadOnlySpan<byte> bytes, out bool value)
    {
        if (bytes.SequenceEqual("true"u8))
        {
            value = true;
            return true;
        }
        value = false;
        return bytes.SequenceEqual("false"u8);
    }

    public static bool TryGetDateTime(ReadOnlySpan<byte> bytes, out DateTime value)
    {
        return Utf8Parser.TryParse(bytes, out value, out _, 'O');
    }

    public static bool TryGetDateTimeOffset(ReadOnlySpan<byte> bytes, out DateTimeOffset value)
    {
        return Utf8Parser.TryParse(bytes, out value, out _, 'O');
    }

    public static bool TryGetDateOnly(ReadOnlySpan<byte> bytes, out DateOnly value)
    {
        if (TryGetDateTime(bytes, out var dateTime))
        {
            value = DateOnly.FromDateTime(dateTime);
            return true;
        }
        value = default;
        return false;
    }

    public static bool TryGetTimeOnly(ReadOnlySpan<byte> bytes, out TimeOnly value)
    {
        if (TryGetDateTime(bytes, out var dateTime))
        {
            value = TimeOnly.FromDateTime(dateTime);
            return true;
        }
        value = default;
        return false;
    }
}

using System.Text;

namespace Benchmark;

public enum NumericValueKinds
{
    Integer1Digit,        // 7
    Integer2Digits,       // 42
    Integer4Digits,       // 1234
    Integer7Digits,       // 1234567
    Integer19Digits,      // 8234567890123456789
    Integer1To7Digits,    // 7, 1234567
    Integer1Underscore,   // 1_000
    Integer2Underscores,  // 1_000_000
    Float,                // 3.14
    FloatExponent,        // 6.02e-23
    FloatIntUnderscore,   // 1_000.5
    FloatFracUnderscore,  // 3.141_592
    FloatUnderscore65B,   // 1.<59 digits>_123, 64 bytes without '_'
    FloatLongUnderscore,  // 1.<80 digits>_123, 85 bytes without '_'
    LocalDate,            // 1979-05-27
    LocalDateYear0,       // 0979-05-27
    LocalTime,            // 12:30:45
    LocalTimeHour0,       // 07:32:45
    LocalTimeNoSeconds,   // 12:30
    LocalTimeFraction,    // 12:30:45.123
    LocalDateTime,        // 1979-05-27T12:30:45
    LocalDateTimeSpace,   // 1979-05-27 12:30:45
    LocalDateTimeNoSec,   // 1979-05-27T12:30
    OffsetDateTimeZ,      // 1979-05-27T12:30:45Z
    OffsetDateTimeZYear0, // 0979-05-27T12:30:45Z
    OffsetDateTimeOffset, // 1979-05-27T12:30:45+09:00
    Mixed,                // about 85.5% integers, 9.5% floats, 5% dates and times
    NegativeInteger,      // -1234, 1 to 7 digits
    FloatLeadingZero,     // 0.52
    String,               // "12345678"
    Boolean,              // true, false, true, ...
}

public enum NumericDocumentKinds
{
    Integer,              // 1 to 7 digits
    Float,                // 3.14
    LocalDate,            // 1979-05-27
    LocalTime,            // 12:30:45
    OffsetDateTimeZ,      // 1979-05-27T12:30:45Z
    Mixed,                // about 85.5% integers, 9.5% floats, 5% dates and times
}

// Deterministic inputs shared by the numeric benchmarks. Lines always end with '\n'.
internal static class NumericBenchmarkData
{
    public const int ValueCount = 1000;

    private const int Seed = 12345;

    // One array: values = [<value>, <value>, ...] with ValueCount values.
    public static byte[] Array(NumericValueKinds kind)
    {
        var random = new Random(Seed);
        var values = Enumerable.Range(0, ValueCount).Select(i => kind == NumericValueKinds.Boolean ? (i % 2 == 0 ? "true" : "false") : Value(random, kind));
        return Encoding.UTF8.GetBytes($"values = [{string.Join(", ", values)}]\n");
    }

    // One table: key<i> = <value>, i = 0..ValueCount - 1.
    public static byte[] KeyValues(NumericDocumentKinds kind)
    {
        var random = new Random(Seed);
        var builder = new StringBuilder();
        for (int i = 0; i < ValueCount; i++)
        {
            builder.Append("key").Append(i).Append(" = ").Append(Value(random, kind)).Append('\n');
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private static string Value(Random random, NumericDocumentKinds kind)
        => kind switch
        {
            NumericDocumentKinds.Integer => Integer(random),
            NumericDocumentKinds.Float => Value(random, NumericValueKinds.Float),
            NumericDocumentKinds.LocalDate => Value(random, NumericValueKinds.LocalDate),
            NumericDocumentKinds.LocalTime => Value(random, NumericValueKinds.LocalTime),
            NumericDocumentKinds.OffsetDateTimeZ => Value(random, NumericValueKinds.OffsetDateTimeZ),
            NumericDocumentKinds.Mixed => Mixed(random),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private static string Value(Random random, NumericValueKinds kind)
        => kind switch
        {
            NumericValueKinds.Integer1Digit => Digits(random, 1),
            NumericValueKinds.Integer2Digits => Digits(random, 2),
            NumericValueKinds.Integer4Digits => Digits(random, 4),
            NumericValueKinds.Integer7Digits => Digits(random, 7),
            NumericValueKinds.Integer19Digits => $"8{Digits(random, 18)}",
            NumericValueKinds.Integer1To7Digits => Integer(random),
            NumericValueKinds.Integer1Underscore => $"{Digits(random, 1)}_{Digits(random, 3)}",
            NumericValueKinds.Integer2Underscores => $"{Digits(random, 1)}_{Digits(random, 3)}_{Digits(random, 3)}",
            NumericValueKinds.Float => $"{Digits(random, 1)}.{Digits(random, 2)}",
            NumericValueKinds.FloatExponent => $"{Digits(random, 1)}.{Digits(random, 2)}e-{random.Next(10, 30)}",
            NumericValueKinds.FloatIntUnderscore => $"{Digits(random, 1)}_{Digits(random, 3)}.{Digits(random, 1)}",
            NumericValueKinds.FloatFracUnderscore => $"{Digits(random, 1)}.{Digits(random, 3)}_{Digits(random, 3)}",
            NumericValueKinds.FloatUnderscore65B => $"{Digits(random, 1)}.{Digits(random, 59)}_{Digits(random, 3)}",
            NumericValueKinds.FloatLongUnderscore => $"{Digits(random, 1)}.{Digits(random, 80)}_{Digits(random, 3)}",
            NumericValueKinds.LocalDate => Date(random),
            NumericValueKinds.LocalDateYear0 => DateYear0(random),
            NumericValueKinds.LocalTime => Time(random),
            NumericValueKinds.LocalTimeHour0 => $"0{random.Next(10)}:{random.Next(60):00}:{random.Next(60):00}",
            NumericValueKinds.LocalTimeNoSeconds => $"{random.Next(10, 24)}:{random.Next(60):00}",
            NumericValueKinds.LocalTimeFraction => $"{Time(random)}.{random.Next(1000):000}",
            NumericValueKinds.LocalDateTime => $"{Date(random)}T{Time(random)}",
            NumericValueKinds.LocalDateTimeSpace => $"{Date(random)} {Time(random)}",
            NumericValueKinds.LocalDateTimeNoSec => $"{Date(random)}T{random.Next(10, 24)}:{random.Next(60):00}",
            NumericValueKinds.OffsetDateTimeZ => $"{Date(random)}T{Time(random)}Z",
            NumericValueKinds.OffsetDateTimeZYear0 => $"{DateYear0(random)}T{Time(random)}Z",
            NumericValueKinds.OffsetDateTimeOffset => $"{Date(random)}T{Time(random)}+09:00",
            NumericValueKinds.Mixed => Mixed(random),
            NumericValueKinds.NegativeInteger => $"-{Integer(random)}",
            NumericValueKinds.FloatLeadingZero => $"0.{Digits(random, 2)}",
            NumericValueKinds.String => $"\"{Digits(random, 8)}\"",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private static string Mixed(Random random)
    {
        if (random.Next(100) < 5)
        {
            return random.Next(4) switch
            {
                0 => Value(random, NumericValueKinds.LocalDate),
                1 => Value(random, NumericValueKinds.LocalTime),
                2 => Value(random, NumericValueKinds.LocalDateTime),
                _ => Value(random, NumericValueKinds.OffsetDateTimeZ),
            };
        }
        return random.Next(10) == 0 ? Value(random, NumericValueKinds.Float) : Integer(random);
    }

    private static string Integer(Random random)
        => Digits(random, random.Next(1, 8));

    // The first digit is never 0.
    private static string Digits(Random random, int count)
    {
        var digits = new char[count];
        digits[0] = (char)('0' + random.Next(1, 10));
        for (int i = 1; i < count; i++)
        {
            digits[i] = (char)('0' + random.Next(10));
        }
        return new string(digits);
    }

    private static string Date(Random random)
        => $"{random.Next(1970, 2040)}-{random.Next(1, 13):00}-{random.Next(1, 29):00}";

    private static string DateYear0(Random random)
        => $"0{random.Next(1, 1000):000}-{random.Next(1, 13):00}-{random.Next(1, 29):00}";

    private static string Time(Random random)
        => $"{random.Next(10, 24)}:{random.Next(60):00}:{random.Next(60):00}";
}

using CsToml;
using Tomlyn.Serialization;

#pragma warning disable CS8618

namespace Benchmark.Model;


[CsToml.TomlSerializedObject]
public partial class TestTomlSerializedObject
{
    [TomlValueOnSerialized]
    public string Str { get; set; }

    [TomlValueOnSerialized]
    public long Long { get; set; }

    [TomlValueOnSerialized]
    public double Float { get; set; }

    [TomlValueOnSerialized]
    public bool Boolean { get; set; }

    [TomlValueOnSerialized]
    public DateTimeOffset OffsetDateTime { get; set; }

    [TomlValueOnSerialized]
    public DateTime LocalDateTime { get; set; }

    [TomlValueOnSerialized]
    public string[]? Array { get; set; }

    [TomlValueOnSerialized]
    public Table? Table { get; set; }

    [TomlValueOnSerialized]
    public List<Table2>? ArrayOfTable { get; set; }
}

[TomlSerializedObject]
public partial class Table
{
    [TomlValueOnSerialized]
    public string? Value { get; set; }
}

[TomlSerializedObject]
public partial class Table2
{
    [TomlValueOnSerialized]
    public string? Value { get; set; }
}

// Tomlyn source generator (NativeAOT / trimming friendly).
// Uses the same default options (property names as they are) as the reflection-based benchmarks.
[TomlSerializable(typeof(TestTomlSerializedObject))]
[TomlSerializable(typeof(Tomlyn.Model.TomlTable))]
internal partial class TomlynContext : TomlSerializerContext
{
}
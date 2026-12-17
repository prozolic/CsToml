using BenchmarkDotNet.Attributes;
using CsToml;

namespace Benchmark;

// Parsing by value kind (inputs in NumericBenchmarkData): one array with 1000 values, all of the same
// kind except for Mixed. Time and allocation are per value and include building the array.
public class NumericValueParseBenchmark
{
    private static readonly CsTomlSerializerOptions Options = CsTomlSerializerOptions.Default with { Spec = TomlSpec.Version110 };

#pragma warning disable CS8618
    private byte[] tomlText;
#pragma warning restore CS8618

    [ParamsAllValues]
    public NumericValueKinds ValueKind { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        tomlText = NumericBenchmarkData.Array(ValueKind);
    }

    [BenchmarkCategory("Benchmark"), Benchmark(OperationsPerInvoke = NumericBenchmarkData.ValueCount)]
    public TomlDocument Parse_Array()
        => CsTomlSerializer.Deserialize<TomlDocument>(tomlText, Options);
}

// Parsing of documents with 1000 lines "key<i> = <value>" (inputs in NumericBenchmarkData), which adds the cost of
// the keys and the table. Time and allocation are per line.
public class NumericDocumentParseBenchmark
{
    private static readonly CsTomlSerializerOptions Options = CsTomlSerializerOptions.Default with { Spec = TomlSpec.Version110 };

#pragma warning disable CS8618
    private byte[] tomlText;
#pragma warning restore CS8618

    [ParamsAllValues]
    public NumericDocumentKinds DocumentKind { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        tomlText = NumericBenchmarkData.KeyValues(DocumentKind);
    }

    [BenchmarkCategory("Benchmark"), Benchmark(OperationsPerInvoke = NumericBenchmarkData.ValueCount)]
    public TomlDocument Parse_KeyValues()
        => CsTomlSerializer.Deserialize<TomlDocument>(tomlText, Options);
}

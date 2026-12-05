using BenchmarkDotNet.Attributes;
using CsToml;

namespace Benchmark;

// Serialization of parsed documents and a dictionary. The worst case is ArrayOfTablesSerializationBenchmark.
//   Serialize_BareKeys:    best case: 1000 bare keys with integers in the root table. It is the first to move when
//                          the JIT runs out of inline budget, and Dynamic PGO can switch it between two levels,
//                          so compare it over several launches.
//   Serialize_Config:      usual case: config.toml with comments, strings, arrays and tables.
//   Serialize_QuotedMixed: usual case: [tables] of mixed bare, basic and literal keys.
//   Serialize_StringKeyDictionary: Dictionary<string, long> with 32 entries, which does not go through TomlDocument.
// Each method sets up only its own input so that one method's setup does not change another's PGO profile.
public class DocumentSerializationBenchmark
{
#pragma warning disable CS8618
    private TomlDocument document;
    private Dictionary<string, long> stringKeyDictionary;
#pragma warning restore CS8618

    [GlobalSetup(Target = nameof(Serialize_BareKeys))]
    public void SetupBareKeys()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.BareKeys());
    }

    [GlobalSetup(Target = nameof(Serialize_Config))]
    public void SetupConfig()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.ConfigToml());
    }

    [GlobalSetup(Target = nameof(Serialize_QuotedMixed))]
    public void SetupQuotedMixed()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.QuotedMixed());
    }

    [GlobalSetup(Target = nameof(Serialize_StringKeyDictionary))]
    public void SetupStringKeyDictionary()
    {
        stringKeyDictionary = new Dictionary<string, long>();
        for (int i = 0; i < 32; i++)
        {
            stringKeyDictionary.Add("key" + i, i);
        }
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Serialize_BareKeys()
    {
        using var result = CsTomlSerializer.Serialize(document);
        return result.ByteSpan.Length;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Serialize_Config()
    {
        using var result = CsTomlSerializer.Serialize(document);
        return result.ByteSpan.Length;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Serialize_QuotedMixed()
    {
        using var result = CsTomlSerializer.Serialize(document);
        return result.ByteSpan.Length;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Serialize_StringKeyDictionary()
    {
        using var result = CsTomlSerializer.Serialize(stringKeyDictionary);
        return result.ByteSpan.Length;
    }
}

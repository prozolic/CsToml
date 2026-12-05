using BenchmarkDotNet.Attributes;
using CsToml;

namespace Benchmark;

// Parsing by key style (inputs in KeyBenchmarkData).
//   Parse_BareKeys:     best case in key style: 1000 bare keys in one table. Every key is new, so per line it is
//                       slower than Parse_QuotedMixed.
//   Parse_QuotedMixed:  usual case: tables of mixed bare, basic and literal keys; from the second table on the
//                       parser reuses the previous table's keys.
//   Parse_DottedQuoted: worst case per line: three keys per line, two of them quoted, with dotted-key descent.
//   Parse_ArrayOfTablesAlternatingQuoting: worst case for key reuse: the same key name changes its quoting
//                       between neighboring tables.
public class KeyStyleParseBenchmark
{
#pragma warning disable CS8618
    private byte[] bareKeys;
    private byte[] quotedMixed;
    private byte[] dottedQuoted;
    private byte[] arrayOfTablesAlternatingQuoting;
#pragma warning restore CS8618

    [GlobalSetup]
    public void GlobalSetup()
    {
        bareKeys = KeyBenchmarkData.BareKeys();
        quotedMixed = KeyBenchmarkData.QuotedMixed();
        dottedQuoted = KeyBenchmarkData.DottedQuoted();
        arrayOfTablesAlternatingQuoting = KeyBenchmarkData.ArrayOfTablesAlternatingQuoting();
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TomlDocument Parse_BareKeys()
        => CsTomlSerializer.Deserialize<TomlDocument>(bareKeys);

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TomlDocument Parse_QuotedMixed()
        => CsTomlSerializer.Deserialize<TomlDocument>(quotedMixed);

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TomlDocument Parse_DottedQuoted()
        => CsTomlSerializer.Deserialize<TomlDocument>(dottedQuoted);

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TomlDocument Parse_ArrayOfTablesAlternatingQuoting()
        => CsTomlSerializer.Deserialize<TomlDocument>(arrayOfTablesAlternatingQuoting);
}

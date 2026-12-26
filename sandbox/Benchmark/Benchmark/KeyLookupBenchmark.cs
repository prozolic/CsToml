using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using CsToml;
using System.Text;
using Tomlyn;
using RSteinToml = RStein.TOML;

namespace Benchmark;

// Key lookup in each library's document model on KeyBenchmarkData.Grid (50 tables x 20 integer keys).
//   Hit:  look up every table and key by string (1000 lookups) and sum the values.
//   Miss: look up 20 missing keys in every table (1000 lookups) with each library's non-adding check;
//         Tommy's indexer would add a placeholder node for a missing key, so it uses HasKey;
//         RStein.TOML's indexer throws KeyNotFoundException, so it uses ContainsKey.
// The CsToml baseline includes the UTF-16 to UTF-8 conversion of each key; the _Utf8 rows skip it.
// RStein.TOML creates a TomlKey from each string key; the _TomlKey rows create the keys in the setup.
// Tomlet uses the Entries dictionary, because GetSubTable, GetLong and ContainsKey parse the string as a dotted
// or quoted key on every call.
// RStein.TOML keeps integers as strings, so the RStein Hit rows also parse the integer on every lookup.
// Each library parses only in its own methods' setup so that one library does not change another's PGO profile.
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class KeyLookupBenchmark
{
#pragma warning disable CS8618
    private string[] tableNames;
    private string[] keyNames;
    private string[] missingKeyNames;
    private byte[][] tableNamesUtf8;
    private byte[][] keyNamesUtf8;
    private byte[][] missingKeyNamesUtf8;
    private RSteinToml.TomlKey[] tableTomlKeys;
    private RSteinToml.TomlKey[] keyTomlKeys;
    private RSteinToml.TomlKey[] missingKeyTomlKeys;
    private TomlDocument csTomlDocument;
    private Tomlyn.Model.TomlTable tomlynTable;
    private Tomlet.Models.TomlDocument tomletDocument;
    private Tommy.TomlTable tommyTable;
    private RSteinToml.TomlTable rsteinTable;
#pragma warning restore CS8618

    private void SetupKeys()
    {
        tableNames = Enumerable.Range(0, KeyBenchmarkData.GridTableCount).Select(t => "table" + t).ToArray();
        keyNames = Enumerable.Range(0, KeyBenchmarkData.GridKeyCount).Select(i => "key" + i).ToArray();
        missingKeyNames = Enumerable.Range(0, KeyBenchmarkData.GridKeyCount).Select(i => "nokey" + i).ToArray();
        tableNamesUtf8 = tableNames.Select(Encoding.UTF8.GetBytes).ToArray();
        keyNamesUtf8 = keyNames.Select(Encoding.UTF8.GetBytes).ToArray();
        missingKeyNamesUtf8 = missingKeyNames.Select(Encoding.UTF8.GetBytes).ToArray();
    }

    private static string GridText()
        => Encoding.UTF8.GetString(KeyBenchmarkData.Grid());

    [GlobalSetup(Targets = [nameof(CsToml_Hit), nameof(CsToml_Hit_Utf8), nameof(CsToml_Miss), nameof(CsToml_Miss_Utf8)])]
    public void SetupCsToml()
    {
        SetupKeys();
        csTomlDocument = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.Grid());
    }

    [GlobalSetup(Targets = [nameof(Tomlyn_Hit), nameof(Tomlyn_Miss)])]
    public void SetupTomlyn()
    {
        SetupKeys();
        tomlynTable = TomlSerializer.Deserialize<Tomlyn.Model.TomlTable>(GridText())!;
    }

    [GlobalSetup(Targets = [nameof(Tomlet_Hit), nameof(Tomlet_Miss)])]
    public void SetupTomlet()
    {
        SetupKeys();
        tomletDocument = new Tomlet.TomlParser().Parse(GridText());
    }

    [GlobalSetup(Targets = [nameof(Tommy_Hit), nameof(Tommy_Miss)])]
    public void SetupTommy()
    {
        SetupKeys();
        using var reader = new StringReader(GridText());
        tommyTable = Tommy.TOML.Parse(reader);
    }

    [GlobalSetup(Targets = [nameof(RStein_Hit), nameof(RStein_Hit_TomlKey), nameof(RStein_Miss), nameof(RStein_Miss_TomlKey)])]
    public void SetupRStein()
    {
        SetupKeys();
        tableTomlKeys = tableNames.Select(name => new RSteinToml.TomlKey(name)).ToArray();
        keyTomlKeys = keyNames.Select(name => new RSteinToml.TomlKey(name)).ToArray();
        missingKeyTomlKeys = missingKeyNames.Select(name => new RSteinToml.TomlKey(name)).ToArray();
        rsteinTable = RSteinToml.TomlSerializer.Deserialize(GridText());
    }

    [BenchmarkCategory("Hit"), Benchmark(Baseline = true)]
    public long CsToml_Hit()
    {
        var root = csTomlDocument.RootNode;
        long sum = 0;
        foreach (var tableName in tableNames)
        {
            var table = root[tableName];
            foreach (var keyName in keyNames)
            {
                sum += table[keyName].GetInt64();
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long CsToml_Hit_Utf8()
    {
        var root = csTomlDocument.RootNode;
        long sum = 0;
        foreach (var tableName in tableNamesUtf8)
        {
            var table = root[(ReadOnlySpan<byte>)tableName];
            foreach (var keyName in keyNamesUtf8)
            {
                sum += table[(ReadOnlySpan<byte>)keyName].GetInt64();
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long Tomlyn_Hit()
    {
        long sum = 0;
        foreach (var tableName in tableNames)
        {
            var table = (Tomlyn.Model.TomlTable)tomlynTable[tableName];
            foreach (var keyName in keyNames)
            {
                sum += (long)table[keyName];
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long Tomlet_Hit()
    {
        long sum = 0;
        foreach (var tableName in tableNames)
        {
            var entries = ((Tomlet.Models.TomlTable)tomletDocument.Entries[tableName]).Entries;
            foreach (var keyName in keyNames)
            {
                sum += ((Tomlet.Models.TomlLong)entries[keyName]).Value;
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long Tommy_Hit()
    {
        long sum = 0;
        foreach (var tableName in tableNames)
        {
            var table = tommyTable[tableName];
            foreach (var keyName in keyNames)
            {
                sum += table[keyName].AsInteger.Value;
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long RStein_Hit()
    {
        long sum = 0;
        foreach (var tableName in tableNames)
        {
            var table = rsteinTable[tableName];
            foreach (var keyName in keyNames)
            {
                sum += (long?)table[keyName] ?? 0;
            }
        }
        return sum;
    }

    [BenchmarkCategory("Hit"), Benchmark]
    public long RStein_Hit_TomlKey()
    {
        long sum = 0;
        foreach (var tableKey in tableTomlKeys)
        {
            var table = rsteinTable[tableKey];
            foreach (var key in keyTomlKeys)
            {
                sum += (long?)table[key] ?? 0;
            }
        }
        return sum;
    }

    [BenchmarkCategory("Miss"), Benchmark(Baseline = true)]
    public int CsToml_Miss()
    {
        var root = csTomlDocument.RootNode;
        var found = 0;
        foreach (var tableName in tableNames)
        {
            var table = root[tableName];
            foreach (var keyName in missingKeyNames)
            {
                if (table[keyName].HasValue)
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int CsToml_Miss_Utf8()
    {
        var root = csTomlDocument.RootNode;
        var found = 0;
        foreach (var tableName in tableNamesUtf8)
        {
            var table = root[(ReadOnlySpan<byte>)tableName];
            foreach (var keyName in missingKeyNamesUtf8)
            {
                if (table[(ReadOnlySpan<byte>)keyName].HasValue)
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int Tomlyn_Miss()
    {
        var found = 0;
        foreach (var tableName in tableNames)
        {
            var table = (Tomlyn.Model.TomlTable)tomlynTable[tableName];
            foreach (var keyName in missingKeyNames)
            {
                if (table.ContainsKey(keyName))
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int Tomlet_Miss()
    {
        var found = 0;
        foreach (var tableName in tableNames)
        {
            var entries = ((Tomlet.Models.TomlTable)tomletDocument.Entries[tableName]).Entries;
            foreach (var keyName in missingKeyNames)
            {
                if (entries.ContainsKey(keyName))
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int Tommy_Miss()
    {
        var found = 0;
        foreach (var tableName in tableNames)
        {
            var table = tommyTable[tableName];
            foreach (var keyName in missingKeyNames)
            {
                if (table.HasKey(keyName))
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int RStein_Miss()
    {
        var found = 0;
        foreach (var tableName in tableNames)
        {
            var table = (RSteinToml.TomlTable)rsteinTable[tableName];
            foreach (var keyName in missingKeyNames)
            {
                if (table.ContainsKey(keyName))
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Miss"), Benchmark]
    public int RStein_Miss_TomlKey()
    {
        var found = 0;
        foreach (var tableKey in tableTomlKeys)
        {
            var table = (RSteinToml.TomlTable)rsteinTable[tableKey];
            foreach (var key in missingKeyTomlKeys)
            {
                if (table.ContainsKey(key))
                {
                    found++;
                }
            }
        }
        return found;
    }
}

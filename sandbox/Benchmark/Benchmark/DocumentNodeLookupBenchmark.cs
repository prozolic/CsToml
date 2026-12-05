using BenchmarkDotNet.Attributes;
using Benchmark.Model;
using CsToml;
using System.Text;

namespace Benchmark;

// Lookup through TomlDocumentNode on parsed documents.
//   Lookup_Utf8Hit:   best case, 1000 hits with UTF-8 keys on KeyBenchmarkData.Grid.
//   Lookup_Utf16Hit:  the usual root["table"]["key"] form, including the UTF-16 to UTF-8 conversion.
//   Lookup_Utf8Miss:  regression watch: 1000 misses, which slowed down when the hit path sped up; read it with Lookup_Utf8Hit.
//   Walk_KeyGetString: enumerates config.toml recursively and converts every key to a string.
//   GetValue_*:       the conversion half of Deserialize<T>, without parsing.
// Each method sets up only its own document so that one method's setup does not change another's PGO profile.
public class DocumentNodeLookupBenchmark
{
#pragma warning disable CS8618
    private TomlDocument document;
    private string[] tableNames;
    private string[] keyNames;
    private byte[][] tableNamesUtf8;
    private byte[][] keyNamesUtf8;
    private byte[][] missingKeysUtf8;
#pragma warning restore CS8618

    [GlobalSetup(Targets = [nameof(Lookup_Utf8Hit), nameof(Lookup_Utf16Hit), nameof(Lookup_Utf8Miss)])]
    public void SetupGrid()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.Grid());
        tableNames = Enumerable.Range(0, KeyBenchmarkData.GridTableCount).Select(t => "table" + t).ToArray();
        keyNames = Enumerable.Range(0, KeyBenchmarkData.GridKeyCount).Select(i => "key" + i).ToArray();
        tableNamesUtf8 = tableNames.Select(Encoding.UTF8.GetBytes).ToArray();
        keyNamesUtf8 = keyNames.Select(Encoding.UTF8.GetBytes).ToArray();
        missingKeysUtf8 = Enumerable.Range(0, KeyBenchmarkData.GridKeyCount).Select(i => Encoding.UTF8.GetBytes("nokey" + i)).ToArray();
    }

    [GlobalSetup(Target = nameof(Walk_KeyGetString))]
    public void SetupConfig()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.ConfigToml());
    }

    [GlobalSetup(Target = nameof(GetValue_Object))]
    public void SetupObject()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(ClassDeserializationBenchmark.TomlText));
    }

    [GlobalSetup(Target = nameof(GetValue_StringKeyDictionary))]
    public void SetupStringKeys()
    {
        document = CsTomlSerializer.Deserialize<TomlDocument>(KeyBenchmarkData.StringKeys32());
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public long Lookup_Utf8Hit()
    {
        var root = document.RootNode;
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

    [BenchmarkCategory("Benchmark"), Benchmark]
    public long Lookup_Utf16Hit()
    {
        var root = document.RootNode;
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

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Lookup_Utf8Miss()
    {
        var root = document.RootNode;
        var found = 0;
        foreach (var tableName in tableNamesUtf8)
        {
            var table = root[(ReadOnlySpan<byte>)tableName];
            foreach (var keyName in missingKeysUtf8)
            {
                if (table[(ReadOnlySpan<byte>)keyName].HasValue)
                {
                    found++;
                }
            }
        }
        return found;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int Walk_KeyGetString()
        => WalkKeys(document.RootNode);

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TestTomlSerializedObject GetValue_Object()
        => document.RootNode.GetValue<TestTomlSerializedObject>();

    [BenchmarkCategory("Benchmark"), Benchmark]
    public Dictionary<string, long> GetValue_StringKeyDictionary()
        => document.RootNode.GetValue<Dictionary<string, long>>();

    private static int WalkKeys(TomlDocumentNode node)
    {
        var length = 0;
        foreach (var pair in node)
        {
            length += pair.Key.GetString().Length;
            if (pair.Value.HasNodeOnly)
            {
                length += WalkKeys(pair.Value);
            }
        }
        return length;
    }
}

#nullable enable

using BenchmarkDotNet.Attributes;
using CsToml;
using System.Text;

namespace Benchmark;

// Worst cases for key serialization: TableCount x "[[item]]" with KeyCount keys each.
// Quoted keys (Basic, Literal, Mixed) inside an array of tables are the most sensitive to JIT inlining with
// Dynamic PGO, most of all with bool values, which leave the least work besides the key.
//   KeyStyle:  Bare = field<i>, Basic = "field<i>", Literal = 'field<i>', Mixed = the three in turn.
//   ValueKind: Int = <i>, Bool = true/false in turn.
public class ArrayOfTablesSerializationBenchmark
{
    public enum KeyStyles { Bare, Basic, Literal, Mixed }

    public enum ValueKinds { Int, Bool }

    private const int TableCount = 200;
    private const int KeyCount = 10;

#pragma warning disable CS8618
    private TomlDocument document;
#pragma warning restore CS8618

    [Params(KeyStyles.Bare, KeyStyles.Basic, KeyStyles.Literal, KeyStyles.Mixed)]
    public KeyStyles KeyStyle { get; set; }

    [Params(ValueKinds.Int, ValueKinds.Bool)]
    public ValueKinds ValueKind { get; set; }

    [GlobalSetup]
    public void GlobalSetup()
    {
        var builder = new StringBuilder();
        for (int t = 0; t < TableCount; t++)
        {
            builder.Append("[[item]]\n");
            for (int i = 0; i < KeyCount; i++)
            {
                builder.Append(Key(i)).Append(" = ");
                if (ValueKind == ValueKinds.Bool)
                {
                    builder.Append(i % 2 == 0 ? "true" : "false");
                }
                else
                {
                    builder.Append(i);
                }
                builder.Append('\n');
            }
        }
        document = CsTomlSerializer.Deserialize<TomlDocument>(Encoding.UTF8.GetBytes(builder.ToString()));
    }

    private string Key(int i)
    {
        var style = KeyStyle == KeyStyles.Mixed ? (KeyStyles)(i % 3) : KeyStyle;
        return style switch
        {
            KeyStyles.Basic => $"\"field{i}\"",
            KeyStyles.Literal => $"'field{i}'",
            _ => $"field{i}",
        };
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public int CsToml_Serialize_ArrayOfTables()
    {
        using var result = CsTomlSerializer.Serialize(document);
        return result.ByteSpan.Length;
    }
}

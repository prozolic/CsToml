using System.Text;

namespace Benchmark;

// Deterministic inputs shared by the key benchmarks. Lines always end with '\n'.
internal static class KeyBenchmarkData
{
    public const int GridTableCount = 50;
    public const int GridKeyCount = 20;

    // One table: k<i> = <i>, i = 0..999.
    public static byte[] BareKeys()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < 1000; i++)
        {
            builder.Append('k').Append(i).Append(" = ").Append(i).Append('\n');
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    // 50 x ["table <t>"], each with 20 keys cycling "key <i>" = <i>, 'lit<i>' = "v", bare<i> = true.
    public static byte[] QuotedMixed()
    {
        var builder = new StringBuilder();
        for (int t = 0; t < 50; t++)
        {
            builder.Append("[\"table ").Append(t).Append("\"]\n");
            for (int i = 0; i < 20; i++)
            {
                switch (i % 3)
                {
                    case 0:
                        builder.Append("\"key ").Append(i).Append("\" = ").Append(i).Append('\n');
                        break;
                    case 1:
                        builder.Append("'lit").Append(i).Append("' = \"v\"\n");
                        break;
                    default:
                        builder.Append("bare").Append(i).Append(" = true\n");
                        break;
                }
            }
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    // a.'b<i % 50>'."c <i>" = <i>, i = 0..999.
    public static byte[] DottedQuoted()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < 1000; i++)
        {
            builder.Append("a.'b").Append(i % 50).Append("'.\"c ").Append(i).Append("\" = ").Append(i).Append('\n');
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    // 200 x [[item]] with 10 keys each; the key i of table t is bare, "basic" or 'literal' by (t + i) % 3,
    // so the same key name changes its quoting from one table to the next.
    public static byte[] ArrayOfTablesAlternatingQuoting()
    {
        var builder = new StringBuilder();
        for (int t = 0; t < 200; t++)
        {
            builder.Append("[[item]]\n");
            for (int i = 0; i < 10; i++)
            {
                switch ((t + i) % 3)
                {
                    case 0:
                        builder.Append("field").Append(i);
                        break;
                    case 1:
                        builder.Append("\"field").Append(i).Append('"');
                        break;
                    default:
                        builder.Append("'field").Append(i).Append('\'');
                        break;
                }
                builder.Append(" = ").Append(i).Append('\n');
            }
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    // GridTableCount x [table<t>], each with key<i> = <i>, i = 0..GridKeyCount-1.
    public static byte[] Grid()
    {
        var builder = new StringBuilder();
        for (int t = 0; t < GridTableCount; t++)
        {
            builder.Append("[table").Append(t).Append("]\n");
            for (int i = 0; i < GridKeyCount; i++)
            {
                builder.Append("key").Append(i).Append(" = ").Append(i).Append('\n');
            }
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    // One table: key<i> = <i>, i = 0..31.
    public static byte[] StringKeys32()
    {
        var builder = new StringBuilder();
        for (int i = 0; i < 32; i++)
        {
            builder.Append("key").Append(i).Append(" = ").Append(i).Append('\n');
        }
        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    public static byte[] ConfigToml()
        => File.ReadAllBytes(Path.Combine(Constants.TomlDirectoryPath, "config.toml"));
}

using CsToml.Error;
using CsToml.Values;
using System.Collections;
using System.Diagnostics;

namespace CsToml.Formatter;

public sealed class IGroupingFormatter<TKey, TValue> : ITomlValueFormatter<IGrouping<TKey, TValue>>
{
    public IGrouping<TKey, TValue> Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    { 
        if (rootNode.NodeCount == 0)
        {
            if (rootNode.ValueOrNull is TomlTable table)
            {
                var tableDocumentNode = new TomlDocumentNode(table);
                return Deserialize(ref tableDocumentNode, options);
            }
            else if (rootNode.ValueOrNull is TomlInlineTable inlineTable)
            {
                var tableDocumentNode = new TomlDocumentNode(inlineTable.Table);
                return Deserialize(ref tableDocumentNode, options);
            }
            return Grouping.Empty;
        }

        var keyFormatter = options.Resolver.GetFormatter<TKey>();
        var valueFormatter = options.Resolver.GetFormatter<IEnumerable<TValue>>();

        foreach ((var key, var value) in rootNode.Table!.KeyValuePairs)
        {
            if (value is not TomlTable)
            {
                var keyNode = new TomlDocumentNode(key);
                var valueNode = TomlDocumentNode.CreateNode(value);

                return new Grouping(
                    keyFormatter!.Deserialize(ref keyNode, options),
                    valueFormatter!.Deserialize(ref valueNode, options));
            }
            else
            {
                return Grouping.Empty;
            }
        }
        return Grouping.Empty;
    }

    public void Serialize(ref Utf8TomlDocumentWriter writer, IGrouping<TKey, TValue> target, CsTomlSerializerOptions options)
    {
        if (target == null)
        {
            ExceptionHelper.ThrowSerializationFailed(typeof(IGrouping<TKey, TValue>));
            return;
        }

        var keyFormatter = options.Resolver.GetFormatter<TKey>();
        var valueFormatter = options.Resolver.GetFormatter<IEnumerable<TValue>>();

        if (writer.IsRoot || writer.State == TomlValueState.ArrayOfTableForMulitiLine)
        {
            keyFormatter!.Serialize(ref writer, target.Key, options);
            writer.WriteEqual();
            writer.BeginCurrentState(TomlValueState.ArrayOfTable);
            valueFormatter!.Serialize(ref writer, target, options);
            writer.EndCurrentState();
            return;
        }

        writer.BeginCurrentState(TomlValueState.ArrayOfTable);
        writer.BeginInlineTable();
        keyFormatter!.Serialize(ref writer, target.Key, options);
        writer.WriteEqual();
        valueFormatter!.Serialize(ref writer, target, options);
        writer.EndInlineTable();
        writer.EndCurrentState();
    }

    [DebuggerDisplay("Key = {Key}")]
    private sealed class Grouping : IGrouping<TKey, TValue>
    {
        public static readonly Grouping Empty = new(default!, Array.Empty<TValue>());
        private readonly TKey key;
        private readonly IEnumerable<TValue> values;

        public Grouping(TKey key, IEnumerable<TValue> values)
        {
            this.key = key;
            this.values = values;
        }

        public TKey Key => key;

        public IEnumerator<TValue> GetEnumerator()
        {
            return values.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return values.GetEnumerator();
        }
    }
}

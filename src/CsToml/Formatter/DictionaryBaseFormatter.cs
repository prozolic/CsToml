using CsToml.Error;
using CsToml.Utility;
using CsToml.Values;
using System.Collections;

namespace CsToml.Formatter;

public abstract class DictionaryBaseFormatter<TKey, TValue, TDictionary, TMediator> : ITomlValueFormatter<TDictionary>
    where TDictionary : IEnumerable<KeyValuePair<TKey, TValue>>
{
    public TDictionary Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (rootNode.NodeCount == 0)
        {
            if (rootNode.ValueOrNull is TomlTable table)
            {
                var tableDocumentNode = new TomlDocumentNode(table);
                return options.Resolver.GetFormatter<TDictionary>()!.Deserialize(ref tableDocumentNode, options);
            }
            else if (rootNode.ValueOrNull is TomlInlineTable inlineTable)
            {
                var tableDocumentNode = new TomlDocumentNode(inlineTable.Table);
                return options.Resolver.GetFormatter<TDictionary>()!.Deserialize(ref tableDocumentNode, options);
            }
            return Complete(CreateMediator(0));
        }
        else
        {
            var dictionary = CreateMediator(rootNode.NodeCount);
            var keyFormatter = options.Resolver.GetFormatter<TKey>();

            foreach ((var key, var value) in rootNode.Table!.KeyValuePairs)
            {
                var keyNode = new TomlDocumentNode(key);
                var valueNode = TomlDocumentNode.CreateNode(value);
                if (value is TomlTable && typeof(TValue) == typeof(object))
                {
                    AddValue(dictionary,
                        keyFormatter!.Deserialize(ref keyNode, options),
                        (TValue)options.Resolver.GetFormatter<IDictionary<TKey, TValue>>()!.Deserialize(ref valueNode, options));
                }
                else
                {
                    AddValue(dictionary,
                        keyFormatter!.Deserialize(ref keyNode, options),
                        options.Resolver.GetFormatter<TValue>()!.Deserialize(ref valueNode, options));
                }
            }

            return Complete(dictionary);
        }
    }

    public void Serialize(ref Utf8TomlDocumentWriter writer, TDictionary target, CsTomlSerializerOptions options)
    {
        if (target == null)
        {
            ExceptionHelper.ThrowSerializationFailed(typeof(TDictionary));
            return;
        }

        var applyHeaderStyle = options.SerializeOptions.TableStyle == TomlTableStyle.Header && (writer.State == TomlValueState.Default || writer.State == TomlValueState.Table);
        if (!writer.IsRoot)
        {
            var state = writer.State == TomlValueState.ArrayOfTableForMulitiLine ? TomlValueState.ArrayOfTableForMulitiLine
                : applyHeaderStyle ? TomlValueState.Table : TomlValueState.ArrayOfTable;
            writer.BeginCurrentState(state);
        }
        var inlineValue = writer.State != TomlValueState.ArrayOfTable;

        KeyValuePair<TKey, TValue> current;
        var enumerator = applyHeaderStyle ? target.OrderBy(x => x.Value is IDictionary).GetEnumerator() : target.GetEnumerator();
        using (var en = enumerator)
        {
            if (!writer.IsRoot)
            {
                writer.BeginScope();
            }
            if (!en.MoveNext())
            {
                goto END;
            }

            current = en.Current;
            SerializeKeyValue(ref writer, applyHeaderStyle, inlineValue, current, options);
            if (!en.MoveNext())
            {
                goto ENDKEYVALUE;
            }

            do
            {
                if (!(applyHeaderStyle && current.Value is IDictionary))
                    writer.EndKeyValue();
                current = en.Current;
                SerializeKeyValue(ref writer, applyHeaderStyle, inlineValue, en.Current, options);
            } while (en.MoveNext());
        }
    ENDKEYVALUE:
        if (!(applyHeaderStyle && current.Value is IDictionary))
            writer.EndKeyValue(true);
    END:
        writer.EndScope();
        if (!writer.IsRoot)
            writer.EndCurrentState();

        static void SerializeKeyValue(ref Utf8TomlDocumentWriter writer, bool applyHeaderStyle, bool inlineValue, KeyValuePair<TKey, TValue> pair, CsTomlSerializerOptions options)
        {
            var (key, value) = pair;

            if (value is IDictionary dict)
            {
                if (applyHeaderStyle)
                {
                    writer.WriteTableHeaderForPrimitive(key);
                    writer.WriteNewLine();
                    if (dict.Count > 0)
                    {
                        writer.BeginCurrentState(TomlValueState.Table);
                        writer.PushKeyForPrimitive(key);
                        options.Resolver.GetFormatter<TValue>()!.Serialize(ref writer, value!, options);
                        writer.PopKey();
                        writer.EndCurrentState();
                    }
                }
                else
                {
                    writer.WriteKeyForPrimitive(key);
                    writer.WriteEqual();
                    writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                    options.Resolver.GetFormatter<TValue>()!.Serialize(ref writer, value!, options);
                    writer.EndCurrentState();
                }
            }
            else
            {
                writer.WriteKeyForPrimitive(key);
                writer.WriteEqual();
                if (inlineValue)
                {
                    writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                    options.Resolver.GetFormatter<TValue>()!.Serialize(ref writer, value!, options);
                    writer.EndCurrentState();
                }
                else
                {
                    options.Resolver.GetFormatter<TValue>()!.Serialize(ref writer, value!, options);
                }
            }

        }
    }

    protected abstract void AddValue(TMediator mediator, TKey key, TValue value);

    protected abstract TDictionary Complete(TMediator dictionary);

    protected abstract TMediator CreateMediator(int capacity);
}


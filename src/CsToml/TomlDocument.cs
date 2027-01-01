using CsToml.Error;
using CsToml.Formatter.Resolver;
using CsToml.Utility;
using CsToml.Values;
using System.Diagnostics;
using System.Runtime.CompilerServices; // InlineArray16<T>

namespace CsToml;

[DebuggerDisplay("Toml Document = {table.Count}")]
public partial class TomlDocument
{
    private readonly TomlTable table;

    public TomlDocumentNode RootNode
        => new(table);

    public long LineNumber { get; internal set; }

    public TomlDocument()
    {
        table = new();
        LineNumber = 0;
    }

    public IDictionary<TKey, TValue> ToDictionary<TKey, TValue>() where TKey : notnull
    {
        var rootNode = RootNode;
        return TomlValueFormatterResolver.Instance.GetFormatter<IDictionary<TKey, TValue>>()!.Deserialize(ref rootNode, CsTomlSerializerOptions.Default);
    }

    internal bool ToTomlString(ref Utf8TomlDocumentWriter writer)
    {
        table.ToTomlString(ref writer);
        return true;
    }

    internal void Parse(ref Utf8SequenceReader reader, CsTomlSerializerOptions options)
    {
        var initialComments = default(InlineArray16<TomlString>);
        Span<TomlString> initialCommentsSpan = initialComments;
        var commentsBuilder = new InlineArrayBuilder<TomlString>(initialCommentsSpan);

        List<CsTomlParseException>? exceptions = null;
        TomlTable currentTable = table;
        var tableDepth = 0;

        // Key-reuse sources: keys repeat because same-schema tables repeat, so the
        // previously completed sibling table (mirror) already holds identical key instances.
        TomlTable? tableKeyMirror = null;
        TomlTable? previousTable = null;
        TomlTable? aotPreviousElement = null;
        TomlTable? aotCurrentElement = null;

        var parser = new CsTomlParser(ref reader, options);

        while (parser.Read())
        {
            try
            {
                switch (parser.CurrentState)
                {
                    case ParserState.Comment:
                        if (!parser.IsEndComment)
                        {
                            commentsBuilder.Add(parser.ReadComment());
                        }
                        else
                        {
                            // Currently, only validation is performed for end comments.
                            parser.ReadEndComment();
                        }
                        continue;

                    case ParserState.KeyValue:
                        var keyValueTable = currentTable;
                        var keyMirror = tableKeyMirror;
                        var depth = tableDepth;
                        var readResult = parser.reader.ReadKey(true, keyMirror, out var key);
                        while (readResult == ReadKeyResult.FoundDot)
                        {
                            parser.reader.EnsureCanNest(depth++);
                            keyValueTable = keyValueTable.GetOrAddKeyTable(key);
                            keyMirror = keyMirror?.TryGetMirrorChild(key);
                            readResult = parser.reader.ReadKey(false, keyMirror, out key);
                        }

                        var value = parser.reader.ReadValue(depth);
                        var entryIndex = keyValueTable.AddKeyValue(key, value);
                        if (commentsBuilder.Count > 0)
                        {
                            commentsBuilder.CopyToAndReturn(keyValueTable.AddKeyValueComments(entryIndex, commentsBuilder.Count));
                        }
                        break;

                    case ParserState.TableHeader:
                        currentTable = table;
                        tableDepth = 0;
                        var readTableHeaderResult = parser.reader.ReadTableHeaderKey(true, currentTable, out var tableHeaderKey);
                        var tableMirror = default(TomlTable);
                        while (readTableHeaderResult == ReadKeyResult.FoundDot)
                        {
                            parser.reader.EnsureCanNest(tableDepth);
                            currentTable = currentTable.GetOrAddTableHeaderKeyTable(tableHeaderKey, out _);
                            tableDepth++;
                            tableMirror = currentTable == aotCurrentElement ? aotPreviousElement : tableMirror?.TryGetMirrorChild(tableHeaderKey);
                            readTableHeaderResult = parser.reader.ReadTableHeaderKey(false, currentTable, out tableHeaderKey);
                        }

                        parser.reader.EnsureCanNest(tableDepth);
                        currentTable = currentTable.AddTableHeaderKeyLastTable(tableHeaderKey);
                        tableDepth++;
                        var structuralMirror = tableMirror?.TryGetMirrorChild(tableHeaderKey);
                        if (structuralMirror is not null)
                        {
                            currentTable.EnsureCapacity(structuralMirror.Count);
                        }
                        tableKeyMirror = structuralMirror ?? previousTable;
                        previousTable = currentTable;
                        if (commentsBuilder.Count > 0)
                        {
                            commentsBuilder.CopyToAndReturn(currentTable.AddComments(commentsBuilder.Count));
                        }
                        break;

                    case ParserState.ArrayOfTablesHeader:
                        currentTable = table;
                        tableDepth = 0;
                        var readArrayOfTableHeaderResult = parser.reader.ReadArrayOfTableHeaderKey(true, currentTable, out var arrayOfTableHeaderKey);
                        while (readArrayOfTableHeaderResult == ReadKeyResult.FoundDot)
                        {
                            parser.reader.EnsureCanNest(tableDepth);
                            currentTable = currentTable.GetOrAddArrayOfTableHeaderKeyTable(arrayOfTableHeaderKey);
                            tableDepth++;
                            readArrayOfTableHeaderResult = parser.reader.ReadArrayOfTableHeaderKey(false, currentTable, out arrayOfTableHeaderKey);
                        }
                        parser.reader.EnsureCanNest(tableDepth);
                        currentTable = currentTable.AddArrayOfTableHeaderKeyLastTable(arrayOfTableHeaderKey, out var tableArray, out aotPreviousElement);
                        tableDepth++;
                        if (aotPreviousElement is not null)
                        {
                            currentTable.EnsureCapacity(aotPreviousElement.Count);
                        }
                        aotCurrentElement = currentTable;
                        tableKeyMirror = aotPreviousElement;
                        previousTable = currentTable;
                        if (commentsBuilder.Count > 0)
                        {
                            commentsBuilder.CopyToAndReturn(tableArray.AddComments(commentsBuilder.Count));
                        }
                        break;
                }

                if (!parser.ReadEnd())
                {
                    break;
                }
                if (parser.CurrentState == ParserState.ThrowException)
                {
                    (exceptions ??= new()).Add(parser.GetException()!);
                }
            }
            catch (CsTomlException cte)
            {
                (exceptions ??= new()).Add(new CsTomlParseException(cte, parser.LineNumber));
                parser.reader.SkipOneLine();
            }
        }

        LineNumber = parser.LineNumber;
        if (exceptions is not null)
        {
            throw new CsTomlSerializeException(
                "Exceptions were thrown while parsing TOML. See the 'ParseExceptions' property for details about any errors.",
                exceptions);
        }
    }
}

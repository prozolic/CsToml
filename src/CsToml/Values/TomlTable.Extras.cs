using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CsToml.Values;

internal sealed partial class TomlTable
{
    private const TomlTableState CommentStates = TomlTableState.HeaderComments | TomlTableState.KeyValueComments;

    // The comment flags of state tell what this holds:
    //   neither flag                        null
    //   HeaderComments only                 TomlString[]
    //   KeyValueComments only               List<KeyValueComments>
    //   HeaderComments | KeyValueComments   TableExtras
    private object? extra;

    private sealed class TableExtras(TomlString[] comments, List<KeyValueComments> keyValueComments)
    {
        public TomlString[] Comments = comments;

        public readonly List<KeyValueComments> KeyValueComments = keyValueComments;
    }

    internal bool HasHeaderComments
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (state & TomlTableState.HeaderComments) != 0;
    }

    internal bool HasKeyValueComments
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => (state & TomlTableState.KeyValueComments) != 0;
    }

    internal ReadOnlySpan<TomlString> CommentSpan => HasHeaderComments ? GetHeaderComments() : default;

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void WriteHeaderComments(ref Utf8TomlDocumentWriter writer)
    {
        WriteComments(ref writer, GetHeaderComments());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void WriteKeyValueComments(ref Utf8TomlDocumentWriter writer, int entryIndex)
    {
        WriteComments(ref writer, FindKeyValueComments(entryIndex));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private TomlString[] GetHeaderComments()
    {
        Debug.Assert((state & TomlTableState.HeaderComments) != 0);
        Debug.Assert((state & TomlTableState.KeyValueComments) != 0 ? extra is TableExtras : extra is TomlString[]);

        return (state & TomlTableState.KeyValueComments) != 0
            ? Unsafe.As<TableExtras>(extra!).Comments
            : Unsafe.As<TomlString[]>(extra!);
    }

    internal Span<TomlString> AddComments(int commentCount)
    {
        Debug.Assert(commentCount > 0);

        TomlString[] comments;
        var start = 0;
        switch (state & CommentStates)
        {
            case TomlTableState.None:
                comments = new TomlString[commentCount];
                extra = comments;
                state |= TomlTableState.HeaderComments;
                break;
            case TomlTableState.HeaderComments:
                comments = (TomlString[])extra!;
                start = comments.Length;
                Array.Resize(ref comments, start + commentCount);
                extra = comments;
                break;
            case TomlTableState.KeyValueComments:
                comments = new TomlString[commentCount];
                extra = new TableExtras(comments, (List<KeyValueComments>)extra!);
                state |= TomlTableState.HeaderComments;
                break;
            default:
                var extras = (TableExtras)extra!;
                comments = extras.Comments;
                start = comments.Length;
                Array.Resize(ref comments, start + commentCount);
                extras.Comments = comments;
                break;
        }
        return comments.AsSpan(start, commentCount);
    }

    internal Span<TomlString> AddKeyValueComments(int entryIndex, int commentCount)
    {
        var values = new TomlString[commentCount];
        List<KeyValueComments> list;
        switch (state & CommentStates)
        {
            case TomlTableState.None:
                list = new List<KeyValueComments>();
                extra = list;
                state |= TomlTableState.KeyValueComments;
                break;
            case TomlTableState.HeaderComments:
                list = new List<KeyValueComments>();
                extra = new TableExtras((TomlString[])extra!, list);
                state |= TomlTableState.KeyValueComments;
                break;
            case TomlTableState.KeyValueComments:
                list = (List<KeyValueComments>)extra!;
                break;
            default:
                list = ((TableExtras)extra!).KeyValueComments;
                break;
        }
        Debug.Assert(list.Count == 0 || list[^1].EntryIndex <= entryIndex);
        list.Add(new KeyValueComments(entryIndex, values));
        return values;
    }

    internal ReadOnlySpan<TomlString> GetKeyValueComments(int entryIndex)
    {
        return HasKeyValueComments ? FindKeyValueComments(entryIndex) : default;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private ReadOnlySpan<TomlString> FindKeyValueComments(int entryIndex)
    {
        Debug.Assert((state & TomlTableState.KeyValueComments) != 0);
        Debug.Assert((state & TomlTableState.HeaderComments) != 0 ? extra is TableExtras : extra is List<KeyValueComments>);

        var list = (state & TomlTableState.HeaderComments) != 0
            ? Unsafe.As<TableExtras>(extra!).KeyValueComments
            : Unsafe.As<List<KeyValueComments>>(extra!);
        var span = CollectionsMarshal.AsSpan(list);
        var low = 0;
        var high = span.Length - 1;
        while (low <= high)
        {
            var middle = (int)(((uint)low + (uint)high) >> 1);
            var index = span[middle].EntryIndex;
            if (index == entryIndex)
            {
                return span[middle].Comments;
            }
            if (index < entryIndex)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }
        return ReadOnlySpan<TomlString>.Empty;
    }
}

using CsToml.Error;
using CsToml.Utility;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CsToml.Values;

internal sealed partial class TomlTable
{
    private TomlTableState state;

    internal bool IsTableHeader => (state & TomlTableState.Header) != 0;

    internal bool IsTableHeaderDefinitionPosition => (state & TomlTableState.Defined) != 0;

    internal bool IsDefinedByDottedKey => (state & TomlTableState.DottedKey) != 0;

    internal bool IsViaArrayOfTables => (state & TomlTableState.ViaArrayOfTables) != 0;

    internal static Span<TomlString> AppendComments(ref List<TomlString>? comments, int commentCount)
    {
        var list = comments ??= new List<TomlString>(commentCount);
        var start = list.Count;
        CollectionsMarshal.SetCount(list, start + commentCount);
        return CollectionsMarshal.AsSpan(list).Slice(start, commentCount);
    }

    internal bool TryGetKey(ReadOnlySpan<byte> key, int hashCode, out TomlDottedKey foundKey)
    {
        return TryGetValueCore(key, hashCode, out foundKey, out _);
    }

    internal TomlTable? TryGetMirrorChild(in TomlHashedKey hashedKey)
    {
        ref var entry = ref FindEntry(hashedKey.Key, hashedKey.HashCode);
        if (Unsafe.IsNullRef(ref entry))
        {
            return null;
        }

        var value = entry.value;
        if (value is TomlTableArray tableArray)
        {
            return tableArray.LastTable;
        }
        return value as TomlTable;
    }

    internal TomlTable GetOrAddArrayOfTableHeaderKeyTable(in TomlHashedKey hashedKey)
    {
        var key = hashedKey.Key;
        var hashCode = hashedKey.HashCode;
        ref var entry = ref FindEntry(key, hashCode);
        if (Unsafe.IsNullRef(ref entry))
        {
            return AddTable(key, hashCode, TomlTableState.Header | TomlTableState.ViaArrayOfTables);
        }

        var value = entry.value;
        if (value is TomlTable table)
        {
            return table;
        }
        if (value is TomlTableArray tableArray)
        {
            return tableArray.LastTable;
        }

        ExceptionHelper.ThrowIncorrectTomlFormat();
        return default;
    }

    internal TomlTable AddArrayOfTableHeaderKeyLastTable(in TomlHashedKey hashedKey, out TomlTableArray tableArray, out TomlTable? previousTable)
    {
        var key = hashedKey.Key;
        var hashCode = hashedKey.HashCode;
        ref var entry = ref FindEntry(key, hashCode);
        TomlTableArray? array;
        if (Unsafe.IsNullRef(ref entry))
        {
            array = new TomlTableArray();
            previousTable = null;
            AddNew(key, hashCode, array);
        }
        else
        {
            var value = entry.value;
            array = value as TomlTableArray;
            if (array == null)
            {
                if (value is TomlTable)
                {
                    ExceptionHelper.ThrowTheArrayOfTablesIsDefinedAsTable(key.Utf16String);
                }
                ExceptionHelper.ThrowIncorrectTomlFormat();
            }
            previousTable = array.LastTable;
        }

        var table = new TomlTable();
        array.Add(table);
        tableArray = array;
        return table;
    }

    internal TomlTable GetOrAddTableHeaderKeyTable(in TomlHashedKey hashedKey, out bool newTable)
    {
        var key = hashedKey.Key;
        var hashCode = hashedKey.HashCode;
        ref var entry = ref FindEntry(key, hashCode);
        if (Unsafe.IsNullRef(ref entry))
        {
            newTable = true;
            return AddTable(key, hashCode, TomlTableState.Header);
        }

        newTable = false;
        var value = entry.value;
        if (value is TomlTable table)
        {
            return table;
        }
        if (value is TomlTableArray tableArray)
        {
            return tableArray.LastTable;
        }

        // key is already defined.
        ExceptionHelper.ThrowKeyIsDefined(key);
        return default;
    }

    internal TomlTable AddTableHeaderKeyLastTable(in TomlHashedKey hashedKey)
    {
        var table = GetOrAddTableHeaderKeyTable(hashedKey, out var newTable);

        if (!newTable)
        {
            if (table.IsTableHeaderDefinitionPosition || table.IsDefinedByDottedKey || !table.IsTableHeader)
            {
                ExceptionHelper.ThrowTableHeaderIsDefined(hashedKey.Key.Utf16String);
            }
        }

        table.state |= TomlTableState.Defined;
        return table;
    }

    internal TomlTable GetOrAddKeyTable(in TomlHashedKey hashedKey)
    {
        var key = hashedKey.Key;
        var hashCode = hashedKey.HashCode;
        ref var entry = ref FindEntry(key, hashCode);
        if (Unsafe.IsNullRef(ref entry))
        {
            return AddTable(key, hashCode, TomlTableState.DottedKey);
        }

        var value = entry.value;
        if (value is TomlTable table)
        {
            if (table.IsTableHeaderDefinitionPosition)
            {
                ExceptionHelper.ThrowTheKeyIsDefinedAsTable();
            }
            table.state |= TomlTableState.DottedKey;
            return table;
        }
        if (value is TomlTableArray)
        {
            ExceptionHelper.ThrowTheKeyIsDefinedAsArrayOfTables();
        }

        ExceptionHelper.ThrowKeyIsDefined(key);
        return default;
    }

    internal int AddKeyValue(in TomlHashedKey hashedKey, TomlValue value)
    {
        var index = TryAdd(hashedKey.Key, hashedKey.HashCode, value);
        if (index < 0)
        {
            ExceptionHelper.ThrowKeyIsDefined(hashedKey.Key);
        }

        return index;
    }

    private TomlTable AddTable(TomlDottedKey key, int hashCode, TomlTableState state)
    {
        var table = new TomlTable(state);
        AddNew(key, hashCode, table);
        return table;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal bool TryGetChildValue(ReadOnlySpan<byte> key, out TomlValue? value)
    {
        if (TryGetValueCore(key, ByteArrayHash.ToInt32(key), out _, out value))
        {
            return true;
        }

        if (!key.Contains(TomlCodes.Symbol.BACKSLASH))
        {
            return false;
        }

        return TryGetChildValueSlow(key, out value);
    }

    private bool TryGetChildValueSlow(ReadOnlySpan<byte> key, out TomlValue? value)
    {
        var reader = new Utf8SequenceReader(key);
        var bufferWriter = RecycleArrayPoolBufferWriter<byte>.Rent();
        try
        {
            while (reader.TryPeek(out var ch))
            {
                if (TomlCodes.IsBackSlash(ch))
                {
                    reader.Advance(1);

                    if (TomlCodes.TryParseEscapeSequence(
                        ref reader,
                        bufferWriter,
                        multiLine: false,
                        supportsEscapeSequenceE: true,
                        supportsEscapeSequenceX: true,
                        throwError: false) == EscapeSequenceResult.Failure)
                    {
                        value = default;
                        return false;
                    }
                    continue;
                }

                bufferWriter.Write(ch);
                reader.Advance(1);
            }

            // search Quoted keys
            var unescapedKey = bufferWriter.WrittenSpan;
            return TryGetValueCore(unescapedKey, ByteArrayHash.ToInt32(unescapedKey), out _, out value);
        }
        finally
        {
            RecycleArrayPoolBufferWriter<byte>.Return(bufferWriter);
        }
    }

    internal IDictionary<object, object> GetDictionary()
    {
        var dictionary = new Dictionary<object, object>(count);
        foreach (ref var entry in entries.AsSpan(0, count))
        {
            dictionary.Add(entry.key.Utf16String, entry.value.GetObject());
        }
        return dictionary;
    }

    private readonly struct KeyValueComments(int entryIndex, TomlString[] comments)
    {
        public readonly int EntryIndex = entryIndex;
        public readonly TomlString[] Comments = comments;
    }
}

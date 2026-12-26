
using CsToml.Error;
using CsToml.Utility;
using CsToml.Values;
using System.Buffers;
using System.Collections.Immutable;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace CsToml;

[DebuggerDisplay("DocumentNode = {NodeCount}")]
[StructLayout(LayoutKind.Auto)]
public struct TomlDocumentNode
{
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly TomlValue value;

    private readonly TomlDottedKey key;

    internal readonly int NodeCount => (value as TomlTable)?.Count ?? 0;

    internal readonly TomlValue Value
    {
        get
        {
            if (key.IsDefault)
            {
                return value is TomlTable ? TomlValue.Empty : value;
            }

            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, nameof(TomlValue));
            return default!;
        }
    }

    internal readonly TomlValue? ValueOrNull => key.IsDefault ? (value is TomlTable ? TomlValue.Empty : value) : null;

    internal readonly bool IsKey => !key.IsDefault;

    internal readonly TomlTable? Table => value as TomlTable;

    public readonly bool HasValue => value.HasValue || !key.IsDefault;

    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly bool HasNodeOnly => value is TomlTable table && table.Count > 0;

    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly bool HasValueOnly => !key.IsDefault || (value is not TomlTable && value.HasValue);

    [EditorBrowsable(EditorBrowsableState.Never)]
    public readonly bool IsTableHeader => (value as TomlTable)?.IsTableHeader ?? false;

    public readonly TomlValueType ValueType => !key.IsDefault ? TomlValueType.Key : value is TomlTable ? TomlValueType.Empty : value.Type;

    public TomlDocumentNode this[ReadOnlySpan<char> key]
    {
        get
        {
            // buffer size to 3 times worst-case (UTF16 -> UTF8)
            var maxBufferSize = (key.Length + 1) * 3;
            if (maxBufferSize < 1024)
            {
                Span<byte> utf8Span = stackalloc byte[maxBufferSize];
                var status = Utf8.FromUtf16(key, utf8Span,  out int charsRead, out int bytesWritten, replaceInvalidSequences: false);
                if (status != System.Buffers.OperationStatus.Done)
                {
                    if (status == OperationStatus.InvalidData)
                        ExceptionHelper.ThrowInvalidByteIncluded();
                    ExceptionHelper.ThrowBufferTooSmallFailed();
                }
                return this[utf8Span[..bytesWritten]];
            }
            else
            {
                var writer = RecycleArrayPoolBufferWriter<byte>.Rent();
                try
                {
                    Utf8Helper.FromUtf16(writer, key);
                    return this[writer.WrittenSpan];
                }
                finally
                {
                    RecycleArrayPoolBufferWriter<byte>.Return(writer);
                }
            }
        }
    }

    public TomlDocumentNode this[ReadOnlySpan<byte> key]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            var target = value as TomlTable ?? (value as TomlInlineTable)?.Table;
            if (target != null && target.TryGetChildValue(key, out var child))
            {
                return CreateNode(child!);
            }
            return new TomlDocumentNode(TomlValue.Empty);
        }
    }

    public TomlDocumentNode this[int index]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (value is TomlArray array)
            {
                var values = array.AsSpan();
                if ((uint)index < (uint)values.Length)
                {
                    return new TomlDocumentNode(values[index]);
                }
            }
            return new TomlDocumentNode(TomlValue.Empty);
        }
    }

    private TomlDocumentNode(TomlValue value, TomlDottedKey key)
    {
        this.value = value;
        this.key = key;
    }

    internal TomlDocumentNode(TomlDottedKey key)
        : this(TomlValue.Empty, key)
    {
    }

    internal TomlDocumentNode(TomlTable table)
        : this(table, default)
    {
    }

    public TomlDocumentNode(TomlValue value)
        : this(value is TomlInlineTable inlineTable ? inlineTable.Table : value, default)
    {
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static TomlDocumentNode CreateNode(TomlValue value)
    {
        return new(value, default);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly ImmutableArray<TomlValue> GetArray()
    {
        if (key.IsDefault)
        {
            return value.GetArray();
        }

        ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "array");
        return default;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly ReadOnlySpan<TomlValue> GetArraySpan()
    {
        if (key.IsDefault)
        {
            return value.GetArraySpan();
        }

        ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "array");
        return default;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly string GetString()
    {
        if (key.IsDefault)
        {
            return value.GetString();
        }

        return key.Utf16String;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly long GetInt64()
    {
        if (key.IsDefault)
        {
            return value.GetInt64();
        }

        if (!TomlKeyConversion.TryGetInt64(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "long");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly double GetDouble()
    {
        if (key.IsDefault)
        {
            return value.GetDouble();
        }

        if (!TomlKeyConversion.TryGetDouble(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "double");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool GetBool()
    {
        if (key.IsDefault)
        {
            return value.GetBool();
        }

        if (!TomlKeyConversion.TryGetBool(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "bool");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly DateTime GetDateTime()
    {
        if (key.IsDefault)
        {
            return value.GetDateTime();
        }

        if (!TomlKeyConversion.TryGetDateTime(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "DateTime");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly DateTimeOffset GetDateTimeOffset()
    {
        if (key.IsDefault)
        {
            return value.GetDateTimeOffset();
        }

        if (!TomlKeyConversion.TryGetDateTimeOffset(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "DateTimeOffset");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly DateOnly GetDateOnly()
    {
        if (key.IsDefault)
        {
            return value.GetDateOnly();
        }

        if (!TomlKeyConversion.TryGetDateOnly(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "DateOnly");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly TimeOnly GetTimeOnly()
    {
        if (key.IsDefault)
        {
            return value.GetTimeOnly();
        }

        if (!TomlKeyConversion.TryGetTimeOnly(key.ValueSpan, out var result))
        {
            ExceptionHelper.ThrowTypeMismatch(TomlValueType.Key, "TimeOnly");
        }
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly object GetObject()
    {
        if (key.IsDefault)
        {
            return value.GetObject();
        }

        return key.ValueSpan.ToArray();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetArray(out ImmutableArray<TomlValue> value)
        => this.value.TryGetArray(out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetArraySpan(out ReadOnlySpan<TomlValue> value)
        => this.value.TryGetArraySpan(out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetString([NotNullWhen(true)] out string? value)
    {
        if (key.IsDefault)
        {
            return this.value.TryGetString(out value);
        }
        value = key.Utf16String;
        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetInt64(out long value)
        => key.IsDefault ? this.value.TryGetInt64(out value) : TomlKeyConversion.TryGetInt64(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetDouble(out double value)
        => key.IsDefault ? this.value.TryGetDouble(out value) : TomlKeyConversion.TryGetDouble(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetBool(out bool value)
        => key.IsDefault ? this.value.TryGetBool(out value) : TomlKeyConversion.TryGetBool(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetDateTime(out DateTime value)
        => key.IsDefault ? this.value.TryGetDateTime(out value) : TomlKeyConversion.TryGetDateTime(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetDateTimeOffset(out DateTimeOffset value)
        => key.IsDefault ? this.value.TryGetDateTimeOffset(out value) : TomlKeyConversion.TryGetDateTimeOffset(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetDateOnly(out DateOnly value)
        => key.IsDefault ? this.value.TryGetDateOnly(out value) : TomlKeyConversion.TryGetDateOnly(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetTimeOnly(out TimeOnly value)
        => key.IsDefault ? this.value.TryGetTimeOnly(out value) : TomlKeyConversion.TryGetTimeOnly(key.ValueSpan, out value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetObject([NotNullWhen(true)] out object? value)
    {
        if (key.IsDefault)
        {
            return this.value.TryGetObject(out value);
        }

        value = key.ValueSpan.ToArray();
        return true;
    }

    public readonly T GetValue<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(CsTomlSerializerOptions? options = null)
    {
        options ??= CsTomlSerializer.DefaultOptions;
        var node = this;

        try
        {
            return options.Resolver.GetFormatter<T>()!.Deserialize(ref node, options);
        }
        catch (CsTomlException cte)
        {
            throw new CsTomlSerializeException("An exception was thrown while deserializing a TOML node. See the 'InnerException' property for details.", cte);
        }
    }

    public readonly bool TryGetValue<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>([MaybeNullWhen(false)] out T value, CsTomlSerializerOptions? options = null)
    {
        if (!HasValue)
        {
            value = default;
            return false;
        }

        options ??= CsTomlSerializer.DefaultOptions;
        var node = this;

        try
        {
            value = options.Resolver.GetFormatter<T>()!.Deserialize(ref node, options);
            return true;
        }
        catch (CsTomlException)
        {
            value = default;
            return false;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public NodeEnumerator GetEnumerator()
        => new (value as TomlTable ?? (value as TomlInlineTable)?.Table, HasValue);

    public override string ToString()
    {
        if (!key.IsDefault)
        {
            return key.Utf16String;
        }

        if (value is TomlTable)
        {
            return string.Empty;
        }

        return value.ToString()!;
    }

    [StructLayout(LayoutKind.Auto)]
    public ref struct NodeEnumerator
    {
        private TomlTable.KeyValuePairEnumerator enumerator;
        private bool hasValue;
        private KeyValuePair<TomlDocumentNode, TomlDocumentNode> current;

        public readonly KeyValuePair<TomlDocumentNode, TomlDocumentNode> Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => current;
        }

        internal NodeEnumerator(TomlTable? table, bool hasValue)
        {
            enumerator = new TomlTable.KeyValuePairEnumerator(table);
            this.hasValue = hasValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            if (!hasValue) return false;

            if (!enumerator.MoveNext())
            {
                return false;
            }

            var pair = enumerator.Current;
            if (pair.Value is TomlTable childTable)
            {
                current = new KeyValuePair<TomlDocumentNode, TomlDocumentNode>(new TomlDocumentNode(pair.Key), new TomlDocumentNode(childTable));
            }
            else
            {
                current = new KeyValuePair<TomlDocumentNode, TomlDocumentNode>(new TomlDocumentNode(pair.Key), new TomlDocumentNode(pair.Value));
            }
            return true;
        }
    }
}

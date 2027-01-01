using CsToml.Error;
using CsToml.Utility;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Unicode;

namespace CsToml.Values;

[DebuggerDisplay("{ToString(),nq}")]
internal readonly struct TomlDottedKey : IEquatable<TomlDottedKey>
{
    private static readonly byte[] EmptyUnquoted = [(byte)TomlStringType.Unquoted];
    private static readonly byte[] EmptyBasic = [(byte)TomlStringType.Basic];
    private static readonly byte[] EmptyLiteral = [(byte)TomlStringType.Literal];

    // Array layout:
    //   [0]   = TomlStringType (Unquoted, Basic or Literal)
    //   [1..] = the key as UTF-8 without quotes or escapes
    // An empty key is the kind byte alone and shares one of the static arrays above.
    [DebuggerBrowsable(DebuggerBrowsableState.Never)]
    private readonly byte[] bytes;

    private TomlDottedKey(byte[] bytes)
    {
        Debug.Assert(bytes.Length >= 1 && (TomlStringType)bytes[0] is TomlStringType.Unquoted or TomlStringType.Basic or TomlStringType.Literal);
        this.bytes = bytes;
    }

    internal static TomlDottedKey Create(ReadOnlySpan<byte> value, TomlStringType kind)
    {
        if (value.Length == 0)
        {
            return new TomlDottedKey(kind switch
            {
                TomlStringType.Unquoted => EmptyUnquoted,
                TomlStringType.Basic => EmptyBasic,
                _ => EmptyLiteral,
            });
        }

        var bytes = new byte[value.Length + 1];
        bytes[0] = (byte)kind;
        value.CopyTo(bytes.AsSpan(1));
        return new TomlDottedKey(bytes);
    }

    internal bool IsDefault => bytes is null;

    internal TomlStringType Kind => (TomlStringType)bytes[0];

    public ReadOnlySpan<byte> ValueSpan
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => MemoryMarshal.CreateReadOnlySpan(ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(bytes), 1), bytes.Length - 1);
    }

    public string Utf16String => Utf8Helper.ToUtf16(ValueSpan);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal void ToTomlString(ref Utf8TomlDocumentWriter writer)
        => writer.WriteDottedKey(ValueSpan, Kind);

    public override string ToString() => IsDefault ? string.Empty : Utf16String;

    public bool Equals(TomlDottedKey other)
    {
        return ReferenceEquals(bytes, other.bytes) || ValueSpan.SequenceEqual(other.ValueSpan);
    }

    public override bool Equals(object? obj)
        => obj is TomlDottedKey other && Equals(other);

    public override int GetHashCode()
        => ByteArrayHash.ToInt32(ValueSpan);
}

internal readonly struct TomlHashedKey
{
    public readonly TomlDottedKey Key;
    public readonly int HashCode;

    internal TomlHashedKey(TomlDottedKey key, int hashCode)
    {
        Debug.Assert(hashCode == ByteArrayHash.ToInt32(key.ValueSpan));
        Key = key;
        HashCode = hashCode;
    }
}

internal readonly struct TomlWriterKey
{
    private readonly byte[] bytes;
    private readonly TomlStringType kind;

    internal TomlWriterKey(byte[] bytes, TomlStringType kind)
    {
        this.bytes = bytes;
        this.kind = kind;
    }

    internal void ToTomlString(ref Utf8TomlDocumentWriter writer)
        => writer.WriteDottedKey(bytes, kind);
}

internal readonly struct BasicKeyParser : ITomlStringParser<TomlDottedKey>
{
    public static TomlDottedKey Parse(ReadOnlySpan<byte> value, TomlTable? mirrorTable)
    {
        if (!Utf8.IsValid(value))
            ExceptionHelper.ThrowInvalidCodePoints();

        return mirrorTable.GetKey(value, TomlStringType.Basic);
    }
}

internal readonly struct LiteralKeyParser : ITomlStringParser<TomlDottedKey>
{
    public static TomlDottedKey Parse(ReadOnlySpan<byte> value, TomlTable? mirrorTable)
    {
        if (!Utf8.IsValid(value))
            ExceptionHelper.ThrowInvalidCodePoints();

        return mirrorTable.GetKey(value, TomlStringType.Literal);
    }
}

using CsToml.Utility;
using System.Runtime.CompilerServices;

namespace CsToml.Values;

internal static class TomlTableHolder
{
    extension(TomlTable? table)
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TomlDottedKey GetKey(ReadOnlySpan<byte> key, TomlStringType kind, out int hashCode)
        {
            var hash = ByteArrayHash.ToInt32(key);
            hashCode = hash;
            if (table != null && table.TryGetKey(key, hash, out var existing) && existing.Kind == kind)
            {
                return existing;
            }

            return TomlDottedKey.Create(key, kind);
        }

        public TomlDottedKey GetKey(ReadOnlySpan<byte> key, TomlStringType kind)
        {
            if (table != null && table.TryGetKey(key, ByteArrayHash.ToInt32(key), out var existing) && existing.Kind == kind)
            {
                return existing;
            }

            return TomlDottedKey.Create(key, kind);
        }
    }
}


namespace CsToml.Values;

internal static class TomlTableHolder
{
    extension(TomlTable? table)
    {
        public TomlDottedKey GetKey(ReadOnlySpan<byte> key, TomlStringType kind)
        {
            if (table != null && table.TryGetKey(key, out var existing) && existing.Kind == kind)
            {
                return existing;
            }

            return TomlDottedKey.Create(key, kind);
        }
    }
}

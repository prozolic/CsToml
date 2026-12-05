using CsToml.Error;
using CsToml.Values;

namespace CsToml.Formatter;

internal sealed class VersionFormatter : ITomlValueFormatter<Version?>
{
    public static readonly VersionFormatter Instance = new VersionFormatter();

    public Version? Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (!rootNode.HasValue)
        {
            return default;
        }

        if (rootNode.ValueOrNull is TomlString tomlString)
        {
            if (Version.TryParse(tomlString.Utf16String.AsSpan(), out var version))
            {
                return version;
            }
        }
        ExceptionHelper.ThrowDeserializationFailed(typeof(Version), rootNode);
        return default;
    }

    public void Serialize(ref Utf8TomlDocumentWriter writer, Version? target, CsTomlSerializerOptions options)
    {
        if (target != null)
        {
            writer.WriteString(target?.ToString());
        }
        else
        {
            ExceptionHelper.ThrowSerializationFailed(typeof(Version));
        }
    }
}

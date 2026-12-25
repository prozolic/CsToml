
namespace CsToml.Values;

[Flags]
internal enum TomlTableState : byte
{
    None = 0,
    Header = 1 << 0,
    Defined = 1 << 1,
    ViaArrayOfTables = 1 << 2,
    HeaderComments = 1 << 3,
    KeyValueComments = 1 << 4,
    DottedKey = 1 << 5,
}

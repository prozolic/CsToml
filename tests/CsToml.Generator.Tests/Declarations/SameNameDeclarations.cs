namespace CsToml.Generator.Tests.SameNameA
{
    [TomlSerializedObject]
    internal partial class SameNameType
    {
        [TomlValueOnSerialized]
        public long Value { get; set; }
    }
}

namespace CsToml.Generator.Tests.SameNameB.@event
{
    [TomlSerializedObject]
    internal partial class SameNameType
    {
        [TomlValueOnSerialized]
        public string? Name { get; set; }
    }
}

namespace CsToml.Generator.Tests
{
    [TomlSerializedObject]
    internal partial class SameNameTypeParent
    {
        [TomlValueOnSerialized]
        public SameNameA.SameNameType? First { get; set; }

        [TomlValueOnSerialized]
        public SameNameB.@event.SameNameType? Second { get; set; }
    }
}

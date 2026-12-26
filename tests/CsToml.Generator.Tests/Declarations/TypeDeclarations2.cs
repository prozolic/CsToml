#pragma warning disable CS8618

using System.Collections.Concurrent;
using CsToml.Generator.Tests;

namespace CsToml.Generator.Other; // Separate namespace for verification.

[TomlSerializedObject]
internal partial struct TestStruct
{
    [TomlValueOnSerialized]
    public int Value { get; set; }

    [TomlValueOnSerialized]
    public string Str { get; set; }
}

[TomlSerializedObject]
internal partial struct TestStruct2
{
    [TomlValueOnSerialized]
    public int Value { get; set; }

    [TomlValueOnSerialized]
    public string[] Strs { get; set; }

    [TomlValueOnSerialized(NullHandling = TomlNullHandling.Ignore)]
    public Simple? Simple { get; set; }
}


[TomlSerializedObject]
internal partial class TypeTable3
{
    [TomlValueOnSerialized]
    public string Value { get; set; }
}

[TomlSerializedObject]
internal partial class TypeTableB
{
    [TomlValueOnSerialized]
    public TypeTableC TableC { get; set; }

    [TomlValueOnSerialized]
    public string Value { get; set; }

    [TomlValueOnSerialized]
    public List<TypeTableE> TableECollection { get; set; }
}

[TomlSerializedObject]
internal partial class GenericType<T>
{
    [TomlValueOnSerialized]
    public T Value { get; set; }

    [TomlValueOnSerialized]
    public T? NullableValue { get; set; }
}

[TomlSerializedObject]
internal partial class GenericArrayType<T>
{
    [TomlValueOnSerialized]
    public T[] Values { get; set; }
}

[TomlSerializedObject]
internal partial class Simple
{
    [TomlValueOnSerialized]
    public string Value { get; set; }
}

[TomlSerializedObject]
internal partial class GenericTypeWhereStruct<T> where T : struct
{
    [TomlValueOnSerialized]
    public T Value { get; set; }

    [TomlValueOnSerialized]
    public T? NullableValue { get; set; }
}

// The generator adds [DynamicallyAccessedMembers] to type parameters, so one the user already annotated must be left alone.
[TomlSerializedObject]
internal partial class GenericTypeWithAnnotatedTypeParameter<[System.Diagnostics.CodeAnalysis.DynamicallyAccessedMembers(System.Diagnostics.CodeAnalysis.DynamicallyAccessedMemberTypes.All)] T>
{
    [TomlValueOnSerialized]
    public T Value { get; set; }
}

[TomlSerializedObject]
internal partial struct SimpleStruct
{
    [TomlValueOnSerialized]
    public string Value { get; set; }
}

[TomlSerializedObject]
public partial class A
{
    [TomlValueOnSerialized]
    public B? B { get; set; }

    [TomlValueOnSerialized]
    public int? Value { get; set; }
}

[TomlSerializedObject]
public partial class B
{
    [TomlValueOnSerialized]
    public string Name { get; set; }
}

[TomlSerializedObject]
internal partial class TypeNamedTables
{
    [TomlValueOnSerialized]
    public Dictionary<string, A> Tables { get; set; }

    [TomlValueOnSerialized]
    public Dictionary<string, Dictionary<string, long>> Nested { get; set; }
}

[TomlSerializedObject]
internal partial class TypeNestedConcurrentQueue
{
    [TomlValueOnSerialized]
    public ConcurrentQueue<SimpleStruct> Queue { get; set; }
}

[TomlSerializedObject]
internal partial class TypeNestedConcurrentQueueParent
{
    [TomlValueOnSerialized]
    public TypeNestedConcurrentQueue Child { get; set; }

    [TomlValueOnSerialized]
    public Dictionary<string, TypeNestedConcurrentQueue> Map { get; set; }
}
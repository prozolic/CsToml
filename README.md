CsToml - TOML Parser/Serializer  for .NET
===

[![MIT License](https://img.shields.io/github/license/prozolic/CsToml)](LICENSE)
[![CsToml](https://img.shields.io/nuget/v/CsToml?label=nuget%20CsToml)](https://www.nuget.org/packages/CsToml)
[![CsToml.Extensions](https://img.shields.io/nuget/v/CsToml.Extensions?label=nuget%20CsToml.Extensions)](https://www.nuget.org/packages/CsToml.Extensions)
[![CsToml.Extensions.Configuration](https://img.shields.io/nuget/v/CsToml.Extensions.Configuration?label=nuget%20CsToml.Extensions.Configuration)](https://www.nuget.org/packages/CsToml.Extensions.Configuration)
[![CsToml.Generator](https://img.shields.io/nuget/v/CsToml.Generator?label=nuget%20CsToml.Generator)](https://www.nuget.org/packages/CsToml.Generator/)

CsToml is a fast, low memory allocation TOML Parser/Serializer for .NET.
You can try it [Playground](https://cstoml-playground.prozolic.workers.dev/).  
For more information about TOML, visit the official website at [https://toml.io/en/](https://toml.io/en/)  

![Parse Toml text](./img/benchmark_parse.png)

> This benchmark parses a string (string) into a TOML object. I used [Tommy](https://github.com/dezhidki/Tommy), [Tomlet](https://github.com/SamboyCoding/Tomlet) and [Tomlyn](https://github.com/xoofx/Tomlyn) for comparison. `CsToml(v1.8.5)` includes additional `UTF8.GetBytes` calls. This benchmark code is [sandbox/Benchmark](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ParseBenchmark.cs).

![Serialize TestTomlSerializedObject (9 values with table and array of tables)](./img/benchmark_serialization.png)
![Deserialize TestTomlSerializedObject (9 values with table and array of tables)](./img/benchmark_deserialization.png)

> This benchmark converts custom class to string and string to custom class. I used [Tomlet](https://github.com/SamboyCoding/Tomlet) and [Tomlyn](https://github.com/xoofx/Tomlyn) for comparison. `CsToml(v1.8.5)` includes additional `UTF8.GetBytes` calls. This benchmark code is [sandbox/Benchmark Deserialization](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ClassDeserializationBenchmark.cs), [sandbox/Benchmark Serialization](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ClassSerializationBenchmark.cs).

CsToml has the following features.

- It complies with [TOML v1.1.0](https://toml.io/en/v1.1.0) by default.
- [TOML v1.0.0](https://toml.io/en/v1.0.0) is also supported as an option.
- .NET 10, .NET 11 are supported.
- Parsing is performed using byte sequences instead of `string`.
- Byte sequences are processed directly by the API defined in `System.Buffers`(`IBufferWriter<byte>`,`ReadOnlySequence<byte>`), resulting in small memory allocation and fast performance.
- Buffers are rented from the pool(`ArrayPool<T>`), reducing the allocation.
- Core APIs are compatible with Native AOT.
- Deserialization has been tested using [the standard TOML v1.0.0 test cases and v1.1.0 test cases](https://github.com/toml-lang/toml-test/tree/master/tests) and all have passed.
- The serialization interface and implementation are influenced by [MemoryPack](https://github.com/Cysharp/MemoryPack) and [VYaml](https://github.com/hadashiA/VYaml).

Table of Contents
---

* [Installation](#installation)
* [Serialize and deserialize TOML sequence (Parse TOML sequence)](#serialize-and-deserialize-toml-sequence-parse-toml-sequence)
* [Serialize and deserialize custom class/struct/record/record struct (CsToml.Generator)](#serialize-and-deserialize-custom-classstructrecordrecord-struct-cstomlgenerator)
* [Built-in support type](#built-in-support-type)
* [Customize Formatter](#customize-formatter)
* [Deserialize API](#deserialize-api)
* [Serialize API](#serialize-api)
* [Other Deserialize/Serialize APIs](#other-deserializeserialize-apis)
* [TomlDocument class](#tomldocument-class)
* [TOML v1.1.0 features overview](#toml-v110-features-overview)
* [Unofficial extension features overview](#unofficial-extension-features-overview)
* [Extensions (CsToml.Extensions)](#extensions-cstomlextensions)
* [Microsoft.Extensions.Configuration extensions (CsToml.Extensions.Configuration)](#microsoftextensionsconfiguration-extensions-cstomlextensionsconfiguration)
* [UnitTest](#unittest)
* [License](#license)

Installation
---

> [!NOTE]
> The official release version is v1.1.0 or higher. Less than v1.1.0 is deprecated.

This library is distributed via NuGet. We target .NET 10, .NET 11.

> PM> Install-Package [CsToml](https://www.nuget.org/packages/CsToml/)

When you install `CsToml.Generator`, it automatically creates code to make your custom classes serializable. Learn more in our [Serialize and deserialize custom class/struct/record/record struct (CsToml.Generator)](#serialize-and-deserialize-custom-classstructrecordrecord-struct-cstomlgenerator). It is basically recommended to install it together with CsToml.  
However, this requires Roslyn 4.3.1 (Visual Studio 2022 version 17.3) or higher.

> PM> Install-Package [CsToml.Generator](https://www.nuget.org/packages/CsToml.Generator/)  

If `CsToml.Extensions` is installed, you can serialize/deserialize from the TOML file path. Learn more in our [Extensions (CsToml.Extensions)](#extensions-cstomlextensions)

> PM> Install-Package [CsToml.Extensions](https://www.nuget.org/packages/CsToml.Extensions/)  

If `CsToml.Extensions.Configuration` is installed, the TOML configuration provider is available. Learn more in our [Microsoft.Extensions.Configuration extensions (CsToml.Extensions.Configuration)](#microsoftextensionsconfiguration-extensions-cstomlextensionsconfiguration)

> PM> Install-Package [CsToml.Extensions.Configuration](https://www.nuget.org/packages/CsToml.Extensions.Configuration/)  

Serialize and deserialize TOML sequence (Parse TOML sequence)
---

`CsTomlSerializer.Deserialize<T>` method supports `ReadOnlySpan<byte>`, `ReadOnlySequence<byte>` and `Stream`.
`CsTomlSerializer.Serialize<T>` method supports a return type of `ByteMemoryResult` as well as it can serialize to `IBufferWriter<byte>` or `Stream`.

```csharp
var tomlText = @"
key = ""value""
number = 123
"u8;

var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
string key = document.RootNode["key"u8].GetString();
long number = document.RootNode["number"u8].GetInt64();

using var result = CsTomlSerializer.Serialize(document);
var utf8Span = result.ByteSpan;
var utf8Memory = result.ByteMemory;
```

You can deserialize/serialize it by using `TomlDocument` class, while still preserving the TOML data structure.  

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
using var result = CsTomlSerializer.Serialize(document);
```

Serialize and deserialize custom `class`/`struct`/`record`/`record struct` (`CsToml.Generator`)
---

Define the `class`, `struct`, `record` and `record struct` to be serialized and assign the `[TomlSerializedObject]` Attribute and the partial keyword.  

```csharp
[TomlSerializedObject]
public partial class CsTomlClass
{
    [TomlValueOnSerialized]
    public string? Key { get; set; }

    [TomlValueOnSerialized]
    public int? Number { get; set; }

    [TomlValueOnSerialized]
    public int[]? Array { get; set; }

    [TomlValueOnSerialized(AliasName = "alias")]
    public string? Value { get; set; }

    [TomlValueOnSerialized]
    public TableClass Table { get; set; } = new TableClass();
}

[TomlSerializedObject]
public partial class TableClass
{
    [TomlValueOnSerialized]
    public string? Key { get; set; }

    [TomlValueOnSerialized]
    public int Number { get; set; }
}
```

Adding the above attributes will generate code for serialization/deserialization using [Source Generators](https://learn.microsoft.com/en-us/dotnet/csharp/roslyn-sdk/source-generators-overview).  
See [Built-in support type](#built-in-support-type) for more information on available property types.

<details><summary>Generated Code(CsTomlClass_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable CS0219 // The variable 'variable' is assigned but its value is never used
#pragma warning disable CS8600 // Converting null literal or possible null value to non-nullable type.
#pragma warning disable CS8601 // Possible null reference assignment.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
#pragma warning disable CS8603 // Possible null reference return.
#pragma warning disable CS8604 // Possible null reference argument for parameter.
#pragma warning disable CS8619 // Possible null reference assignment fix.
#pragma warning disable CS8620 // Argument cannot be used for parameter due to differences in the nullability of reference types.
#pragma warning disable CS8631 // The type cannot be used as type parameter in the generic type or method. Nullability of type argument doesn't match constraint type.

using CsToml;
using CsToml.Error;
using CsToml.Formatter;
using CsToml.Formatter.Resolver;

namespace ConsoleApp;

partial class CsTomlClass : ITomlSerializedObject<CsTomlClass?>
{
    static CsTomlClass? ITomlSerializedObject<CsTomlClass?>.Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (!(rootNode.HasValue || rootNode.IsTableHeader)) return default;

        var __Key__RootNode = rootNode[@"Key"u8];
        var __Key__ = options.Resolver.GetFormatter<string>()!.Deserialize(ref __Key__RootNode, options);
        var __Number__RootNode = rootNode[@"Number"u8];
        var __Number__ = options.Resolver.GetFormatter<int?>()!.Deserialize(ref __Number__RootNode, options);
        var __Value__RootNode = rootNode[@"alias"u8];
        var __Value__ = options.Resolver.GetFormatter<string>()!.Deserialize(ref __Value__RootNode, options);
        var __Array__RootNode = rootNode[@"Array"u8];
        var __Array__ = options.Resolver.GetFormatter<int[]>()!.Deserialize(ref __Array__RootNode, options);
        var __Table__RootNode = rootNode[@"Table"u8];
        var __Table__ = options.Resolver.GetFormatter<global::ConsoleApp.TableClass>()!.Deserialize(ref __Table__RootNode, options);

        var target = new CsTomlClass(){
            Key = __Key__,
            Number = __Number__,
            Value = __Value__,
            Array = __Array__,
            Table = __Table__,
        };

        return target;
    }

    static void ITomlSerializedObject<CsTomlClass?>.Serialize(ref Utf8TomlDocumentWriter writer, CsTomlClass? target, CsTomlSerializerOptions options)
    {
        if (target == null) ThrowIfNull(nameof(target));

        var lastValue_Key = false;
        var lastValue_Number = false;
        var lastValue_Value = false;
        var lastValue_Array = false;
        var lastValue_Table = true;

        writer.BeginScope();
        if (options.SerializeOptions.TableStyle != TomlTableStyle.Header && options.SerializeOptions.ArrayStyle == TomlArrayStyle.Header)
        {
            if (target.Key != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Key"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<string>()!.Serialize(ref writer, target.Key, options);
                writer.EndKeyValue(lastValue_Key);
            }
            if (target.Number != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Number"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<int?>()!.Serialize(ref writer, target.Number, options);
                writer.EndKeyValue(lastValue_Number);
            }
            if (target.Value != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"alias"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<string>()!.Serialize(ref writer, target.Value, options);
                writer.EndKeyValue(lastValue_Value);
            }
            if (target.Array != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Array"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<int[]>()!.Serialize(ref writer, target.Array, options);
                writer.EndKeyValue(lastValue_Array);
            }
            if (options.SerializeOptions.TableStyle == TomlTableStyle.Header && (writer.State == TomlValueState.Default || writer.State == TomlValueState.Table)){
                writer.WriteBareTableHeader(@"Table"u8, skipValidation: true);
                writer.WriteNewLine();
                writer.BeginCurrentState(TomlValueState.Table);
                writer.PushBareKey(CsTomlKeyCache.__generated__Table, skipValidation: true);
                options.Resolver.GetFormatter<global::ConsoleApp.TableClass>()!.Serialize(ref writer, target.Table, options);
                writer.PopKey();
                writer.EndCurrentState();
            }
            else
            {
                writer.WriteBareKey(@"Table"u8, skipValidation: true);
                writer.WriteEqual();
                writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                options.Resolver.GetFormatter<global::ConsoleApp.TableClass>()!.Serialize(ref writer, target.Table, options);
                writer.EndCurrentState();
                writer.EndKeyValue(lastValue_Table);
            }
        }
        else
        {
            if (target.Key != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Key"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<string>()!.Serialize(ref writer, target.Key, options);
                writer.EndKeyValue(lastValue_Key);
            }
            if (target.Number != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Number"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<int?>()!.Serialize(ref writer, target.Number, options);
                writer.EndKeyValue(lastValue_Number);
            }
            if (target.Value != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"alias"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<string>()!.Serialize(ref writer, target.Value, options);
                writer.EndKeyValue(lastValue_Value);
            }
            if (target.Array != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
            {
                writer.WriteBareKey(@"Array"u8, skipValidation: true);
                writer.WriteEqual();
                options.Resolver.GetFormatter<int[]>()!.Serialize(ref writer, target.Array, options);
                writer.EndKeyValue(lastValue_Array);
            }
            if (options.SerializeOptions.TableStyle == TomlTableStyle.Header && (writer.State == TomlValueState.Default || writer.State == TomlValueState.Table)){
                writer.WriteBareTableHeader(@"Table"u8, skipValidation: true);
                writer.WriteNewLine();
                writer.BeginCurrentState(TomlValueState.Table);
                writer.PushBareKey(CsTomlKeyCache.__generated__Table, skipValidation: true);
                options.Resolver.GetFormatter<global::ConsoleApp.TableClass>()!.Serialize(ref writer, target.Table, options);
                writer.PopKey();
                writer.EndCurrentState();
            }
            else
            {
                writer.WriteBareKey(@"Table"u8, skipValidation: true);
                writer.WriteEqual();
                writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                options.Resolver.GetFormatter<global::ConsoleApp.TableClass>()!.Serialize(ref writer, target.Table, options);
                writer.EndCurrentState();
                writer.EndKeyValue(lastValue_Table);
            }
        }
        writer.EndScope();

        static void ThrowIfNull(string args)
        {
            throw new CsTomlException($@"Serialization failed because the argument '{args}' is null.");
        }
    }

    static void ITomlSerializedObjectRegister.Register()
    {
        if (!TomlValueFormatterResolver.BeginRegistration<CsTomlClass>()) return;

        // Register the member formatters first; CsTomlClass itself is published last.
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IEnumerable<char>, IEnumerableFormatter<char>>();
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IList<int>, IListFormatter<int>>();
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.ICollection<int>, ICollectionFormatter<int>>();
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IEnumerable<int>, IEnumerableFormatter<int>>();
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IReadOnlyList<int>, IReadOnlyListFormatter<int>>();
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IReadOnlyCollection<int>, IReadOnlyCollectionFormatter<int>>();
        TomlValueFormatterResolver.Register<global::ConsoleApp.TableClass>();
        TomlValueFormatterResolver.Register<CsTomlClass?, TomlSerializedObjectFormatter<CsTomlClass>>();
    }
}
```

</details>

<details><summary>Generated Code(TableClass_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable CS0219 // The variable 'variable' is assigned but its value is never used
#pragma warning disable CS8600 // Converting null literal or possible null value to non-nullable type.
#pragma warning disable CS8601 // Possible null reference assignment.
#pragma warning disable CS8602 // Dereference of a possibly null reference.
#pragma warning disable CS8603 // Possible null reference return.
#pragma warning disable CS8604 // Possible null reference argument for parameter.
#pragma warning disable CS8619 // Possible null reference assignment fix.
#pragma warning disable CS8620 // Argument cannot be used for parameter due to differences in the nullability of reference types.
#pragma warning disable CS8631 // The type cannot be used as type parameter in the generic type or method. Nullability of type argument doesn't match constraint type.

using CsToml;
using CsToml.Error;
using CsToml.Formatter;
using CsToml.Formatter.Resolver;

namespace ConsoleApp;

partial class TableClass : ITomlSerializedObject<TableClass?>
{
    static TableClass? ITomlSerializedObject<TableClass?>.Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (!(rootNode.HasValue || rootNode.IsTableHeader)) return default;

        var __Key__RootNode = rootNode[@"Key"u8];
        var __Key__ = options.Resolver.GetFormatter<string>()!.Deserialize(ref __Key__RootNode, options);
        var __Number__RootNode = rootNode[@"Number"u8];
        var __Number__ = options.Resolver.GetFormatter<int>()!.Deserialize(ref __Number__RootNode, options);

        var target = new TableClass(){
            Key = __Key__,
            Number = __Number__,
        };

        return target;
    }

    static void ITomlSerializedObject<TableClass?>.Serialize(ref Utf8TomlDocumentWriter writer, TableClass? target, CsTomlSerializerOptions options)
    {
        if (target == null) ThrowIfNull(nameof(target));

        var lastValue_Key = false;
        var lastValue_Number = true;

        writer.BeginScope();
        if (target.Key != null || options.SerializeOptions.DefaultNullHandling == TomlNullHandling.Error)
        {
            writer.WriteBareKey(@"Key"u8, skipValidation: true);
            writer.WriteEqual();
            options.Resolver.GetFormatter<string>()!.Serialize(ref writer, target.Key, options);
            writer.EndKeyValue(lastValue_Key);
        }
        writer.WriteBareKey(@"Number"u8, skipValidation: true);
        writer.WriteEqual();
        options.Resolver.GetFormatter<int>()!.Serialize(ref writer, target.Number, options);
        writer.EndKeyValue(lastValue_Number);
        writer.EndScope();

        static void ThrowIfNull(string args)
        {
            throw new CsTomlException($@"Serialization failed because the argument '{args}' is null.");
        }
    }

    static void ITomlSerializedObjectRegister.Register()
    {
        if (!TomlValueFormatterResolver.BeginRegistration<TableClass>()) return;

        // Register the member formatters first; TableClass itself is published last.
        TomlValueFormatterResolver.Register<global::System.Collections.Generic.IEnumerable<char>, IEnumerableFormatter<char>>();
        TomlValueFormatterResolver.Register<TableClass?, TomlSerializedObjectFormatter<TableClass>>();
    }
}
```

</details>

<details><summary>Generated Code(CsTomlKeyCache_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable

using System.ComponentModel;
using System.Collections.Immutable;

namespace CsToml;

[EditorBrowsable(EditorBrowsableState.Never)]
internal static class CsTomlKeyCache
{
    internal static readonly ImmutableArray<byte> __generated__Table = ImmutableArray.Create("Table"u8);

}
```

</details>

As a result, it can be serialized and deserialized as follows.
Custom type serialization does not preserve the layout of the original TOML text.

```csharp
var tomlText = @"
Key = ""value""
Number = 123
Array = [1, 2, 3]
alias = ""alias""

[Table]
Key = ""value""
Number = 123
"u8;

var value = CsTomlSerializer.Deserialize<CsTomlClass>(tomlText);
using var serializedText = CsTomlSerializer.Serialize(value);

// Key = "value"
// Number = 123
// alias = "alias"
// Array = [ 1, 2, 3 ]
// Table = {Key = "value", Number = 123}
var serializedTomlText = Encoding.UTF8.GetString(serializedText.ByteSpan);
```

### Naming convention support

In v1.7.4 and later versions, the `NamingConvention` property of `[TomlSerializedObject]` can be used to configure automatic naming conversion between property names and TOML keys during serialization and deserialization.
For example, when `TomlNamingConvention.CamelCase` is set, the property name `MyProperty` is converted to the TOML key `myProperty`.
This conversion applies to custom types marked with `[TomlSerializedObject]`.

> [!NOTE]
> From v1.8.0, constructor parameter specification has been removed. It has been replaced with optional properties configurable through option arguments.

```csharp
[TomlSerializedObject(NamingConvention = TomlNamingConvention.CamelCase)]
internal partial class TypeCamelCase
{
    [TomlValueOnSerialized]
    public string MyProperty { get; set; }

    [TomlValueOnSerialized]
    public int AnotherValue { get; set; }
}
```

```csharp
var type = new TypeCamelCase
{
    MyProperty = "test",
    AnotherValue = 42
};

using var serializedText = CsTomlSerializer.Serialize(type);

var serializedTomlText = Encoding.UTF8.GetString(serializedText.ByteSpan);
// myProperty = "test"
// anotherValue = 42
```

The following naming conversion options are supported: `None`, `LowerCase`, `UpperCase`, `PascalCase`, `CamelCase`, `SnakeCase`, `KebabCase`, `ScreamingSnakeCase`, `ScreamingKebabCase`.

For example, when the property name is `MyProperty`:
- `None`: converts to `MyProperty` (no conversion)
- `LowerCase`: converts to `myproperty`
- `UpperCase`: converts to `MYPROPERTY`
- `PascalCase`: converts to `MyProperty`
- `CamelCase`: converts to `myProperty`
- `SnakeCase`: converts to `my_property`
- `KebabCase`: converts to `my-property`
- `ScreamingSnakeCase`: converts to `MY_PROPERTY`
- `ScreamingKebabCase`: converts to `MY-PROPERTY`

```csharp
public enum TomlNamingConvention
{
    None = 0,
    LowerCase = 1,
    UpperCase = 2,
    PascalCase = 3,
    CamelCase = 4,
    SnakeCase = 5,
    KebabCase = 6,
    ScreamingSnakeCase = 7,
    ScreamingKebabCase = 8
}
```

### Properties

`[TomlValueOnSerialized]` serializes public instance properties.
Property names with `[TomlValueOnSerialized]` are used as keys in the TOML document.

```csharp
[TomlSerializedObject]
public partial class CsTomlClass
{
    [TomlValueOnSerialized]
    public string Key { get; set; }
}
```

This is serialized as follows:

```csharp
Key = "value"
```

The key name can also be changed with `[TomlValueOnSerialized(AliasName = "XXXXXX")]`.

> [!NOTE]
> From v1.8.0, constructor parameter specification has been removed. It has been replaced with optional properties configurable through option arguments.

```csharp
[TomlSerializedObject]
public partial class CsTomlClass
{
    [TomlValueOnSerialized(AliasName = "alias")]
    public string Key { get; set; }
}
```

This is serialized as follows:

```csharp
alias = "value"
```

In `CsToml.Generator` v1.3.0 and later versions, read-only properties (those without setters or with private setters) can also be deserialized.

```csharp
[TomlSerializedObject]
internal partial class TypeTable(long intValue, string strValue)
{
    [TomlValueOnSerialized]
    public long IntValue { get; } = intValue;

    [TomlValueOnSerialized]
    public string StrValue { get; private set; } = strValue;
}
```

In v1.7.4 and later versions, the `NullHandling` property of `[TomlValueOnSerialized]` can be used to configure how individual properties handle null values for nullable types (nullable reference types or `Nullable<T>`).
When `TomlNullHandling.Error` is set, serialization throws an error if the property is null. When `TomlNullHandling.Ignore` is set, the property is skipped during serialization if it is null.

> [!NOTE]
> From v1.8.0, constructor parameter specification has been removed. It has been replaced with optional properties configurable through option arguments.

```csharp
[TomlSerializedObject]
internal partial class TypeNullBehaviorMixed
{
    [TomlValueOnSerialized]
    public string Name { get; set; } = "Default";

    [TomlValueOnSerialized(NullHandling = TomlNullHandling.Ignore)]
    public string? SkippableField { get; set; }

    [TomlValueOnSerialized]
    public string? NonSkippableField { get; set; }
}
```

### Constructors

`CsToml.Generator` supports both parameterized and non-parameterized constructors. The choice of constructor is subject to the following rules.

* Non-public constructors are ignored.
* If there is no explicit constructor, use parameterless.
* If there is one parameterless/parameterized constructor, use it.
* If there is more than one constructor, the parameterized constructor with the most matching parameters is automatically selected.
* The condition for a parameterized constructor is that all parameter names must match the corresponding member names (case-insensitive).

```csharp
[TomlSerializedObject]
internal partial class Constructor(string str) // Parameterized constructors are available.
{
    [TomlValueOnSerialized]
    public string Str { get; set; } = str;
}

[TomlSerializedObject]
internal partial class Constructor2
{
    public Constructor2(string str, long intValue)
    {
        Str = str;
        IntValue = intValue;
    }

    // Use this parameterized constructor.
    public Constructor2(bool booleanValue, string str, double floatValue, long intValue)
    {
        Str = str;
        IntValue = intValue;
        FloatValue = floatValue;
        BooleanValue = booleanValue;
    }

    [TomlValueOnSerialized]
    public string Str { get; set; }

    [TomlValueOnSerialized]
    public long IntValue { get; set; }

    [TomlValueOnSerialized]
    public double FloatValue { get; set; }

    [TomlValueOnSerialized]
    public bool BooleanValue { get; set; }
}

[TomlSerializedObject]
internal partial class Constructor3
{
    // Use this parameterized constructor.
    public Constructor3(string str, long intValue)
    {
        Str = str;
        IntValue = intValue;
    }

    [TomlValueOnSerialized]
    public string Str { get; }

    [TomlValueOnSerialized]
    public long IntValue { get;}
}
```

### Union types (.NET 11 / C# 15)

> [!NOTE]
> This will be available starting from v1.9.0.

`CsToml.Generator` supports .NET 11/C# 15 union types: `union` declarations, custom union types marked with `[System.Runtime.CompilerServices.Union]` (including the `TryGetValue`/`HasValue` pattern), and union member provider types (a nested `IUnionMembers` interface with static `Create` methods that the union implements).

A union is always deserialized/serialized as one designated case type `T`, declared with `[TomlUnion<T>]`.  
The TOML output is the plain `T` value with no trace of the union, so a union pinned to a POCO looks exactly like that POCO, and a union pinned to `long` looks like an integer. Instead of making the union type `partial`, the generator emits a dedicated `ITomlValueFormatter<TUnion>` class named `CsToml.Generated.{namespace}.{TypeName}Formatter`, so the union type itself is left untouched.

```csharp
[TomlUnion<long>]
public union IntOrText(long, string);

[TomlSerializedObject]
public partial class Setting
{
    [TomlValueOnSerialized]
    public IntOrText Num { get; set; }
}

var setting = new Setting() { Num = 123L };
using var bytes = CsTomlSerializer.Serialize(setting);
// Num = 123
```

`[TomlUnion<T>]` can be applied in two places.

* On the union type: every usage of the union (e.g. members, collections, `Nullable<T>`) uses `T`. This is required for unions that appear anywhere other than as a direct `[TomlValueOnSerialized]` property.
* On a `[TomlValueOnSerialized]` property whose type is the union: only that member uses `T`, overriding a type-level attribute if present. This is also the only way to pin a union defined in another assembly, a generic union, or a union nested in a generic type (a type-level attribute on such a declaration is reported as `CsTomlError015`). Because the member-level attribute does not reach a wrapped union, these unions cannot be used inside `List<U>`, `U[]` or `U?`.

A union reachable from a `[TomlValueOnSerialized]` member without any `[TomlUnion<T>]` is reported as `CsTomlError011`; `T` must be one of the union's case types (`CsTomlError012`). A member-level attribute on a property whose type merely wraps a union (`List<U>`, `U[]`, `U?`) is reported as `CsTomlError017`; use the type-level attribute for those.

* A union used as a `[TomlValueOnSerialized]` member requires nothing: the parent type's generated registration also registers the union formatter and the formatters of the pinned case (this pre-registration is the only resolution path for enum/collection case types on Native AOT).
* To serialize a union directly, call the generated `XxxFormatter.Register()` once at startup. Registration is first-come-first-served: registering your own `ITomlValueFormatter<TUnion>` earlier silently wins.

```csharp
[TomlUnion<long>]
public union StandaloneIntOrText(long, string);

CsToml.Generated.StandaloneIntOrTextFormatter.Register(); // once at startup
using var bytes = CsTomlSerializer.SerializeValueType(new StandaloneIntOrText(42L)); // 42
```

Serialization semantics:

* If the union holds a case other than `T` (or no value at all), serialization throws `CsTomlException`.
* Deserializing a missing key returns `default` (a valueless union, or `null` for class unions).
* `TryGetValue(out T)` is preferred over the boxed `Value` property when the union declares it.

#### Unions from other libraries

You can also use a union that comes from another library, even if that library does not know about CsToml.
You cannot add `[TomlUnion<T>]` to a type you do not own, so put it on your property instead.
The union must be the type of the property itself.

```csharp
// Lib.dll (no CsToml reference):
//   public union LibIntOrText(long, string);

[TomlSerializedObject]
public partial class Setting
{
    [TomlValueOnSerialized]
    [TomlUnion<long>]
    public LibIntOrText Number { get; set; }   // written as an integer

    [TomlValueOnSerialized]
    [TomlUnion<string>]
    public LibIntOrText Text { get; set; }     // written as a string
}
```

This does not work when the union is inside another type, like `List<LibIntOrText>`, `LibIntOrText[]` or `LibIntOrText?`.
In that case the generator reports `CsTomlError017`, because `[TomlUnion<T>]` on the property cannot reach the union inside.
For your own union types, put `[TomlUnion<T>]` on the union type. For a union from another library, write an `ITomlValueFormatter<LibIntOrText>` by hand and register it with `TomlValueFormatterResolver.Register`. See [Customize Formatter](#customize-formatter).

Also, if `T` is a normal class from that library (not a `[TomlSerializedObject]` type), CsToml needs a formatter for `T` too.

### CsTomlSerializerOptions

If there is no specification, the default is `CsTomlSerializerOptions.Default`.
You can create custom `CsTomlSerializerOptions` using `CsTomlSerializerOptions.Default` and a with expression.

```csharp
// You can create custom options by using a with expression.
var option = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new SerializeOptions { TableStyle = TomlTableStyle.Header }
};
```

#### SerializeOptions.TableStyle

`SerializeOptions.TableStyle` configures whether a custom type with the `[TomlSerializedObject]` attribute or Dictionary class and interface is serialized as TOML table format or TOML inline table format.
This can be configured by passing `TomlTableStyle.Header` for TOML table format, `TomlTableStyle.Default` or `TomlTableStyle.DottedKey` for TOML inline table format.
The default value is `TomlTableStyle.Default`.

For example:

```csharp
// You can create custom options by using a with expression.
var option = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new SerializeOptions { TableStyle = TomlTableStyle.Header }
};

var value = new CsTomlClass() { 
    Key = "value", Number = 123, Array = [1,2,3] , Value = "alias",
    Table = new TableClass() { Key = "kEY", Number = 123 } 
};

using var serializedText = CsTomlSerializer.Serialize<CsTomlClass>(value, option);
```

In the case of TomlTableStyle.Default, serialize as follows.

```toml
Key = "value"
Number = 123
alias = "alias"
Array = [ 1, 2, 3 ]
Table = {Key = "kEY", Number = 123}
```

In the case of TomlTableStyle.Header, serialize as follows.

```toml
Key = "value"
Number = 123
alias = "alias"
Array = [ 1, 2, 3 ]
[Table]
Key = "kEY"
Number = 123
```

#### SerializeOptions.ArrayStyle

This is an optional feature added from v1.8.0.
`SerializeOptions.ArrayStyle` configures whether collection types with the `[TomlSerializedObject]` attribute are serialized as TOML array of tables format or TOML inline table format.
By explicitly setting `TomlArrayStyle.Header`, you can serialize in TOML array of tables format.
The default value is `TomlArrayStyle.Default`.

For example:

```csharp
// You can create custom options by using a with expression.
var option = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new SerializeOptions { ArrayStyle = TomlArrayStyle.Header }
};

var value = new TomlArrayOfTableClass()
{
    Name = "TomlArrayOfTableClass",
    TableClassList = [
        new TableClass() { Key = "This is table 1", Number = 1 },
        new TableClass() { Key = "This is table 2", Number = 2 }
    ]
};

using var serializedText = CsTomlSerializer.Serialize<TomlArrayOfTableClass>(value, option);
```

In the case of TomlArrayStyle.Default, serialize as follows.

```toml
Name = "TomlArrayOfTableClass"
TableClassList = [ {Key = "This is table 1", Number = 1}, {Key = "This is table 2", Number = 2} ]

```

In the case of TomlArrayStyle.Header, serialize as follows.

```toml
Name = "TomlArrayOfTableClass"
[[TableClassList]]
Key = "This is table 1"
Number = 1

[[TableClassList]]
Key = "This is table 2"
Number = 2

```

#### SerializeOptions.DefaultNullHandling

In v1.7.4 and later versions, `SerializeOptions.DefaultNullHandling` can configure the default null handling behavior for properties with nullable reference types or `Nullable<T>` in custom types marked with `[TomlSerializedObject]`.
When `TomlNullHandling.Error` is set, serialization throws an error if any property is null. When `TomlNullHandling.Ignore` is set, properties are skipped during serialization if they are null.
This setting applies to all properties unless overridden by the individual `NullHandling` property in `[TomlValueOnSerialized]`.
The default value of `SerializeOptions.DefaultNullHandling` is `TomlNullHandling.Error`.

```csharp
[TomlSerializedObject]
internal partial class TypeNullBehaviorMixed
{
    [TomlValueOnSerialized]
    public string Name { get; set; } = "Default";

    [TomlValueOnSerialized(NullHandling = TomlNullHandling.Ignore)]
    public string? SkippableField { get; set; }

    [TomlValueOnSerialized]
    public string? NonSkippableField { get; set; }
}
```

```csharp
var type = new TypeNullBehaviorMixed
{
    Name = "Mixed",
    SkippableField = null,
    NonSkippableField = null
};

var options = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new() { DefaultNullHandling = TomlNullHandling.Ignore }
};

// Serialization of properties with null values is skipped (no error is thrown)
using var serializedText = CsTomlSerializer.Serialize(type, options);

var serializedTomlText = Encoding.UTF8.GetString(serializedText.ByteSpan);
// Name = "Mixed"
```

#### Spec

`Spec` selects the TOML specification. The default is `TomlSpec.Version110`; use `TomlSpec.Version100` for TOML v1.0.0.
For more information, please click [TOML v1.1.0 features overview](#toml-v110-features-overview).

#### MaxDepth

`MaxDepth` limits how deeply tables and arrays can be nested when reading TOML. The default is 64.
Each array, each inline table, each part of a table header and each part of a dotted key before the last one counts as one level. For example, `c.d = [1]` under `[a.b]` is 4 levels deep. An array of tables header counts the same as a table header, so `[[a]]` is one level.
TOML nested deeper than this is reported as a parse error (`CsTomlSerializeException`, or `CsTomlException` from `DeserializeValueType`), so untrusted input such as thousands of `[` or `a.a.a...` cannot overflow the stack.
Raise `MaxDepth` only for trusted input. The reader stops before the stack runs out even with a larger value, but converting or serializing a document that is thousands of levels deep can still overflow the stack.

```csharp
var options = CsTomlSerializerOptions.Default with
{
    MaxDepth = 128
};

var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText, options);
```

Built-in support type
---

These types can be serialized/deserialized by default as properties of custom `class`/`struct`/`record`/`record struct`.

* .NET Built-in types(`bool`, `long`, `double`, `string` etc)
* `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`
* `Enum`, `Half`, `Int128`, `UInt128`, `BigInteger`, `BitArray`
* `Uri`, `Version`, `Guid`, `Type`, `Nullable`, `StringBuilder`, `Complex`, `Lazy<>`
* `T[]`, `Memory<>`, `ReadOnlyMemory<>`
* `List<>`, `Stack<>`, `HashSet<>`, `SortedSet<>`, `Queue<>`, `PriorityQueue<,>`, `LinkedList<>`, `ReadOnlyCollection<>`, `BlockingCollection<>`, `SortedList<>`
* `ConcurrentQueue<>`, `ConcurrentStack<>`, `ConcurrentBag<>`, `ConcurrentDictionary<>`
* `IEnumerable<>`, `ICollection<>`, `IReadOnlyCollection<>`, `IList<>`, `IReadOnlyList<>`, `ISet<>`, `IReadOnlySet<>`
* `Dictionary<>`, `ReadOnlyDictionary<>`, `SortedDictionary<>`, `IDictionary<>`, `IReadOnlyDictionary<>`, `ILookup<,>`, `IGrouping<,>`
* `ArrayList`
* `KeyValuePair<>`, `Tuple<,...>`, `ValueTuple<,...>`
* `OrderedDictionary<>`, `ReadOnlySet<>`
* `ImmutableArray<>`, `ImmutableList<>`, `ImmutableStack<>`, `ImmutableQueue<>`, `ImmutableHashSet<>`, `ImmutableSortedSet<>`, `ImmutableDictionary<>`, `ImmutableSortedDictionary<>`
* `IImmutableList<>`, `IImmutableStack<>`, `IImmutableQueue<>`, `IImmutableSet<>`, `IImmutableDictionary<>`
* `FrozenSet<>`, `FrozenDictionary<>`

In v1.9.0 or later, Built-in scalar types (such as `int`, `string`, `bool` and `DateOnly`) and collections read from a TOML array are deserialized only from their matching TOML type. A value of another TOML type is not converted.
For example, the TOML string `"123"` cannot be deserialized to `int`, and the TOML integer `123` cannot be deserialized to `string`.
In this case, `CsTomlException` is thrown. `CsTomlSerializer.Deserialize<T>` throws `CsTomlSerializeException` instead, with the original exception as `InnerException`.

* A TOML integer can also be deserialized to a floating-point type (`double`, `float`, `Half`, `decimal`, and so on).
* `DateOnly` accepts only a local date.
* `TimeOnly` accepts only a local time.
* `char` (a UTF-16 code unit), `TimeSpan` (in ticks), `BigInteger`, `Int128` and `UInt128` are deserialized from a TOML integer.
* `Enum` (by member name), `Guid`, `Uri`, `Version`, `Type` and `StringBuilder` are deserialized from a TOML string.
* `Complex` is deserialized from a TOML array of two numbers.
* `Nullable<T>` returns null only when there is no value. For a value of another TOML type, it throws in the same way as `T`.

In v1.8.6 or earlier, a value was converted to another type when possible (for example, `"123"` to `int`, `1` to `bool`, `3.5` to `long`, and a local date-time to `DateOnly`). `Nullable<T>` returned null when the value could not be converted.

`DateTime` and `DateTimeOffset` also accept other kinds of TOML date-time:

* `DateTime` accepts a local date-time and a local date (as midnight). Both are returned with `DateTimeKind.Unspecified`. It also accepts an offset date-time and converts it to UTC (`DateTimeKind.Utc`).
* `DateTimeOffset` accepts an offset date-time. It also accepts a local date-time or a local date, and gives it the offset of the machine's local time zone.
* A `DateTime` with `DateTimeKind.Utc` is serialized as an offset date-time that ends with `Z`. A `DateTime` of any other kind is serialized as a local date-time.

Customize Formatter
---

`ITomlValueFormatter<T>` is an interface that customizes the serialization behavior of a particular type.
When implementing `ITomlValueFormatter<T>`, you can configure custom types for use with `[TomlSerializedObject]` properties.  

For example, `Custom` structure can implement a custom formatter as follows.

```csharp
public struct Custom
{
    public long Value { get; }

    public Custom(long value)
    {
        Value = value;
    }

    public Custom(string str)
    {
        if (long.TryParse(str.AsSpan(), out var value))
        {
            Value = value;
        }
        else
        {
            Value = 0;
        }
    }
}
```

```csharp
public class CustomFormatter : ITomlValueFormatter<Custom>
{
    public Custom Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (!rootNode.HasValue)
        {
            return default!;
        }
        
        // TOML Integer
        if (rootNode.ValueType == TomlValueType.Integer)
        {
            return new Custom(rootNode.GetInt64());
        }

        // TOML String
        if (rootNode.ValueType == TomlValueType.String)
        {
            return new Custom(rootNode.GetString());
        }

        return default;
    }

    public void Serialize(ref Utf8TomlDocumentWriter writer, Custom target, CsTomlSerializerOptions options)
    {
        writer.WriteInt64(target.Value);
    }
}
```

It is possible to specify the property type of `[TomlValueOnSerialized]`.

```csharp
[TomlSerializedObject]
public partial class Sample
{
    [TomlValueOnSerialized]
    public Custom Key { get; set; }
}
```

You need to register your custom formatter with TomlValueFormatterResolver.Register.

```csharp
TomlValueFormatterResolver.Register(new CustomFormatter()); // Custom type formatter registration.

var sample = CsTomlSerializer.Deserialize<Sample>(@"Key = 12345"u8);
```

Deserialize API
---

Deserialize has `ReadOnlySpan<byte>`, `ReadOnlySequence<byte>` and `Stream`.
The second argument is `CsTomlSerializerOptions`, which is optional in `CsTomlSerializer.Deserialize`.
It may be used to add optional features in the future.  

```csharp
T Deserialize<T>(ReadOnlySpan<byte> tomlText, CsTomlSerializerOptions? options = null)
T Deserialize<T>(ReadOnlySequence<byte> tomlSequence, CsTomlSerializerOptions? options = null)
T Deserialize<T>(Stream stream, CsTomlSerializerOptions? options = null)
ValueTask<T> DeserializeAsync<T>(Stream stream, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default)
```

Asynchronous API is available as `CsTomlSerializer.DeserializeAsync`.
This only supports `Stream`.

```csharp
var ms = new MemoryStream(tomlText); // FileStream is also OK.
var document = await CsTomlSerializer.DeserializeAsync<TomlDocument>(ms);
```

You can deserialize it by using `TomlDocument` class, while still preserving the TOML data structure.  

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
```

You can also deserialize into primitive object type or collection of keys and values, in addition to custom classes with the `[TomlSerializedObject]` Attribute.

```csharp
// dynamic is the same as IDictionary<object, object>
var dict = CsTomlSerializer.Deserialize<dynamic>(tomlText);
var dict2 = CsTomlSerializer.Deserialize<IDictionary<object, object>>(tomlText);
```

If a syntax error is found during deserialization, an `CsTomlSerializeException` is thrown after deserialization.
The contents of the thrown exception can be viewed at `CsTomlSerializeException.ParseExceptions`.

```csharp
var tomlText = @"
key = ""value""
number = ""Error
"u8;

try
{
    // throw CsTomlSerializeException
    var error = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
}
catch (CsTomlSerializeException ctse)
{
    foreach (var cte in ctse.ParseExceptions!)
    {
        // A syntax error (CsTomlException) was thrown while parsing line 3.
        var e = cte.InnerException;         // CsToml.Error.CsTomlException: Escape characters 13 were included.
        var lineNumber = cte.LineNumber;
    }
}
```

Serialize API
---

`Serialize` has four overloads, including synchronous and asynchronous APIs.

```csharp
ByteMemoryResult Serialize<T>(T target, CsTomlSerializerOptions? options = null)
void Serialize<T>(IBufferWriter<byte> bufferWriter, T target, CsTomlSerializerOptions? options = null)
void Serialize<T>(Stream stream, T value, CsTomlSerializerOptions? options = null)
ValueTask SerializeAsync<T>(Stream stream, T value, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default)
```

`IBufferWriter<byte>` serializes directly into the buffer.
If `Span<byte>` or `Memory<byte>` is required, API that returns a `ByteMemoryResult` can be used.

```csharp
var bufferWriter = new ArrayBufferWriter<byte>();
CsTomlSerializer.Serialize(bufferWriter, document);

// The first is obtained by ByteMemoryResult.
using var result = CsTomlSerializer.Serialize(document);
Console.WriteLine(Encoding.UTF8.GetString(result.ByteSpan));
```

Asynchronous API is available as `CsTomlSerializer.SerializeAsync`.
This only supports `Stream`, the same as deserialization.

```csharp
var ms2 = new MemoryStream(65536);
await CsTomlSerializer.SerializeAsync(ms2, document);
Console.WriteLine(Encoding.UTF8.GetString(ms2.ToArray()));
```

Other Deserialize/Serialize APIs
---

`CsTomlSerializer.DeserializeValueType<T>` deserializes TOML values to a specified type.
`CsTomlSerializer.SerializeValueType` serializes the value into TOML format.  
The object can be used with the type listed in [Built-in support type](#built-in-support-type).

```csharp
T DeserializeValueType<T>(ReadOnlySpan<byte> tomlText, CsTomlSerializerOptions? options = null)
T DeserializeValueType<T>(ReadOnlySequence<byte> tomlSequence, CsTomlSerializerOptions? options = null)
ByteMemoryResult SerializeValueType<T>(T target, CsTomlSerializerOptions? options = null)
void SerializeValueType<T>(IBufferWriter<byte> bufferWriter, T target, CsTomlSerializerOptions? options = null)
```

```csharp
var tomlIntValue = CsTomlSerializer.DeserializeValueType<long>("1234"u8);
var tomlStringValue = CsTomlSerializer.DeserializeValueType<string>("\"\\U00000061\\U00000062\\U00000063\""u8); // abc
var tomlDateTimeValue = CsTomlSerializer.DeserializeValueType<DateTime>("2024-10-20T15:16:00"u8);
var tomlArrayValue = CsTomlSerializer.DeserializeValueType<string[]>("[ \"red\", \"yellow\", \"green\" ]"u8);
var tomlinlineTableValue = CsTomlSerializer.DeserializeValueType<IDictionary<string, object>>("{ x = 1, y = 2, z = \"3\" }"u8);
var tomlTupleValue = CsTomlSerializer.DeserializeValueType<Tuple<string,string,string>>("[ \"red\", \"yellow\", \"green\" ]"u8);

using var serializedTomlValue1 = CsTomlSerializer.SerializeValueType(tomlIntValue);
// 1234
using var serializedTomlValue2 = CsTomlSerializer.SerializeValueType(tomlStringValue);
// "abc"
using var serializedTomlValue3 = CsTomlSerializer.SerializeValueType(tomlDateTimeValue);
// 2024-10-20T15:16:00
using var serializedTomlValue4 = CsTomlSerializer.SerializeValueType(tomlArrayValue);
// [ "red", "yellow", "green" ]
using var serializedTomlValue5 = CsTomlSerializer.SerializeValueType(tomlinlineTableValue);
// {x = 1, y = 2, z = "3"}
using var serializedTomlValue6 = CsTomlSerializer.SerializeValueType(tomlTupleValue);
// [ "red", "yellow", "green" ]
```

`TomlDocument` class
---

Use `TomlDocument` when parsing with the TOML structure preserved.  
It can get the TOML value by specifying the indexer in the `TomlDocument.RootNode` property.

### Key/Value Pair

For example, in the following Key/Value Pair

```TOML
key = "value"
```

This can be retrieved as follows.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(toml);
// this[ReadOnlySpan<byte> key]
TomlDocumentNode keyNode = document.RootNode["key"u8]; // this is best performance.
var value = keyNode.GetString(); // value

// this[ReadOnlySpan<char> key]
TomlDocumentNode keyNode = document.RootNode["key"];
var value = keyNode.GetString(); // value
```

The best performance is achieved with `ReadOnlySpan<byte>`.
`ReadOnlySpan<char>` is a little slower because the process of conversion from UTF16 to UTF8 is performed.

### TOML String

For example:

```TOML
key = "value"
```

This can be retrieved as follows.

```csharp
string str = document.RootNode["key"u8].GetString();    // "value"
```

```csharp
if (document.RootNode["key"u8].TryGetString(out string value))
{
    Console.WriteLine(value);   // "value"
}
```

### TOML Integer

For example:

```TOML
key = 1234
```

This can retrieve the value as follows.

```csharp
long value = document.RootNode["key"u8].GetInt64();     // 1234
```

```csharp
if (document.RootNode["key"u8].TryGetInt64(out long value))
{
    Console.WriteLine(value);   // 1234
}
```

You can also get a TOML integer as `double`. Any 64-bit integer works. An integer whose absolute value is larger than 2^53 is rounded to the nearest `double`, the same as the TOML float `N.0`.

```csharp
double doubleValue = document.RootNode["key"u8].GetDouble();    // 1234
```

### TOML Float

For example:

```TOML
key = 3.1415
```

This can retrieve the value as follows.

```csharp
double value = document.RootNode["key"u8].GetDouble();  // 3.1415
```

```csharp
if (document.RootNode["key"u8].TryGetDouble(out double value))
{
    Console.WriteLine(value);    // 3.1415
}
```

You cannot get a TOML float as `long`, even when it has no fractional part (for example, `3.0`). `GetInt64` throws `CsTomlException`, and `TryGetInt64` returns false.

### TOML Boolean

For example:

```TOML
key = true
```

This can retrieve the value as follows.

```csharp
bool value = document.RootNode["key"u8].GetBool();  // true
```

```csharp
if (document.RootNode["key"u8].TryGetBool(out bool value))
{
    Console.WriteLine(value);   // true
}
```

### TOML Offset Date-Time

For example:

```TOML
key = 1979-05-27T07:32:00Z
```

This can retrieve the value as follows.

```csharp
DateTimeOffset dateTimeOffsetValue = document.RootNode["key"u8].GetDateTimeOffset();
```

```csharp
if (document.RootNode["key"u8].TryGetDateTimeOffset(out DateTimeOffset value))
{
    Console.WriteLine(value);
}
```

### TOML Local Date-Time

For example:

```TOML
key = 1979-05-27T07:32:00
```

This can retrieve the value as follows.

```csharp
DateTime value = document.RootNode["key"u8].GetDateTime();
```

```csharp
if (document.RootNode["key"u8].TryGetDateTime(out DateTime value))
{
    Console.WriteLine(value);
}
```

A TOML local date-time has no offset or time zone, so the returned `DateTime` has `DateTimeKind.Unspecified`.

### TOML Local Date

For example:

```TOML
key = 1979-05-27
```

This can retrieve the value as follows.

```csharp
DateOnly value = document.RootNode["key"u8].GetDateOnly();
```

```csharp
if (document.RootNode["key"u8].TryGetDateOnly(out DateOnly value))
{
    Console.WriteLine(value);
}
```

### TOML Local Time

For example:

```TOML
key = 07:32:00
```

This can retrieve the value as follows.

```csharp
TimeOnly value = document.RootNode["key"u8].GetTimeOnly(); 
```

```csharp
if (document.RootNode["key"u8].TryGetTimeOnly(out TimeOnly value))
{
    Console.WriteLine(value);
}
```

### TOML Array

For example:

```TOML
array = [ 1, 2, 3 ]
```

This can retrieve the value as follows.
`TomlValue` is the class that actually has the TOML value, and the value can be retrieved with almost the same API as the `TomlDocumentNode`.

```csharp
ImmutableArray<TomlValue> array = document.RootNode["array"u8].GetArray();
var value0 = array[0].GetInt64(); // 1
var value1 = array[1].GetInt64(); // 2
var value2 = array[2].GetInt64(); // 3

var value00 = document.RootNode["array"u8][0].GetInt64(); // 1
```

```csharp
if (document.RootNode["array"u8].TryGetArray(out ImmutableArray<TomlValue> array))
{
    var value0 = array[0].GetInt64(); // 1
    var value1 = array[1].GetInt64(); // 2
    var value2 = array[2].GetInt64(); // 3
}
```

### TOML Table

For example:

```TOML
[table]
key = "tablevalue"
```

the key/values of that table can also be retrieved as follows.

```csharp
var value = document.RootNode["table"u8]["key"u8].GetString(); // tablevalue
```

### TOML Inline Table

For example:

```TOML
key = { int = 123, type.name = "inline table" }
```

the key/values of that table can also be retrieved as follows.

```csharp
var intValue = document.RootNode["key"u8]["int"u8].GetInt64();              // 123
var typeName = document.RootNode["key"u8]["type"u8]["name"u8].GetString();  // "inline table"
```

### TOML Array of Tables

For example:

```TOML
[[array.of.tables]]

[[array.of.tables]]
key = "value"
array = [ 1, 2, 3 ]

[[array.of.tables]]
key = "value2"
array = [ 4, 5, 6 ]
```

the key/values of that table can also be retrieved as follows.

```csharp
var key1 = document.RootNode["array"u8]["of"u8]["tables"u8][1]["key"u8].GetString();               
// "value"
var arrayIndex1 = document.RootNode["array"u8]["of"u8]["tables"u8][1]["array"u8][0].GetInt64();    
// 1

var key2 = document.RootNode["array"u8]["of"u8]["tables"u8][2]["key"u8].GetString();               
// "value2"
var arrayIndex2 = document.RootNode["array"u8]["of"u8]["tables"u8][2]["array"u8][0].GetInt64();    
// 4
```

### Complex samples.

```TOML
dotted.keys = "value"
configurations = [1, {key = [ { key2 = ["VALUE"]}]}]
```

```csharp
var dottedKeys = document!.RootNode["dotted"u8]["keys"u8].GetString(); // "value"
var configurations = document!.RootNode["configurations"u8][1]["key"u8][0]["key2"u8][0].GetString(); // "VALUE"
```

### TomlDocumentNode API

To retrieve primitive values from `TomlDocumentNode` and `TomlValue`, call the following API.
If an API with the `Get` prefix fails, an `CsTomlException` is thrown and a value is returned if it was successful.
If an API with the `TryGet` prefix fails, false is returned and the value is set to the argument of the out parameter if it was successful.
You can get each TOML value only as the type that matches its TOML type (for example, a TOML string only with `GetString`, and a TOML boolean only with `GetBool`). The only exception is a TOML integer, which you can also get with `GetDouble`.

The API in v1.9.0 or later:

```csharp
public struct TomlDocumentNode
{
    public bool HasValue { get; }
    public TomlValueType ValueType { get; }
    public readonly ImmutableArray<TomlValue> GetArray()
    public readonly ReadOnlySpan<TomlValue> GetArraySpan()
    public readonly string GetString()
    public readonly long GetInt64()
    public readonly double GetDouble()
    public readonly bool GetBool()
    public readonly DateTime GetDateTime()
    public readonly DateTimeOffset GetDateTimeOffset()
    public readonly DateOnly GetDateOnly()
    public readonly TimeOnly GetTimeOnly()
    public readonly object GetObject()
    public readonly bool TryGetArray(out ImmutableArray<TomlValue> value)
    public readonly bool TryGetArraySpan(out ReadOnlySpan<TomlValue> value)
    public readonly bool TryGetString([NotNullWhen(true)] out string? value)
    public readonly bool TryGetInt64(out long value)
    public readonly bool TryGetDouble(out double value)
    public readonly bool TryGetBool(out bool value)
    public readonly bool TryGetDateTime(out DateTime value)
    public readonly bool TryGetDateTimeOffset(out DateTimeOffset value)
    public readonly bool TryGetDateOnly(out DateOnly value)
    public readonly bool TryGetTimeOnly(out TimeOnly value)
    public readonly bool TryGetObject([NotNullWhen(true)] out object? value)
    public readonly T GetValue<T>(CsTomlSerializerOptions? options = null)
    public readonly bool TryGetValue<T>([MaybeNullWhen(false)] out T value, CsTomlSerializerOptions? options = null)
}
```

`GetArraySpan` and `TryGetArraySpan` return the elements of a TOML array or an array of tables as `ReadOnlySpan<TomlValue>`. They do not allocate memory.

`TomlDocumentNode.GetValue<T>` converts the node to `T` with the formatters in `options.Resolver`. If it fails, it throws `CsTomlSerializeException`. `TryGetValue<T>` returns false instead of throwing. It also returns false when the node has no value. `TomlValue` does not have these methods.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>("number = 123"u8);
var number = document.RootNode["number"u8].GetValue<int>(); // 123
```

<details>
<summary>v1.8.6 or earlier</summary>

In v1.8.6 or earlier, you could also get a value as another primitive type (for example, `GetString` on a TOML integer returned `"1234"`). `CanGetValue(TomlValueFeature)` checked whether you could get a value as the given type.

```csharp
public struct TomlDocumentNode
{
    public bool HasValue { get; }
    public TomlValueType ValueType { get; }
    public readonly TomlValue GetTomlValue()
    public readonly bool CanGetValue(TomlValueFeature feature)
    public readonly ReadOnlyCollection<TomlValue> GetArray()
    public readonly TomlValue GetArrayValue(int index)
    public readonly ImmutableArray<TomlValue> GetImmutableArray()
    public readonly string GetString()
    public readonly long GetInt64()
    public readonly double GetDouble()
    public readonly bool GetBool()
    public readonly DateTime GetDateTime()
    public readonly DateTimeOffset GetDateTimeOffset()
    public readonly DateOnly GetDateOnly()
    public readonly TimeOnly GetTimeOnly()
    public readonly object GetObject()
    public readonly T GetNumber<T>() where T : struct, INumberBase<T>
    public T GetValue<T>()
    public readonly bool TryGetArray(out ReadOnlyCollection<TomlValue> value)
    public readonly bool TryGetArrayValue(int index, out TomlValue value)
    public readonly bool TryGetImmutableArray(out ImmutableArray<TomlValue> value)
    public readonly bool TryGetString(out string value)
    public readonly bool TryGetInt64(out long value)
    public readonly bool TryGetDouble(out double value)
    public readonly bool TryGetBool(out bool value)
    public readonly bool TryGetDateTime(out DateTime value)
    public readonly bool TryGetDateTimeOffset(out DateTimeOffset value)
    public readonly bool TryGetDateOnly(out DateOnly value)
    public readonly bool TryGetTimeOnly(out TimeOnly value)
    public readonly bool TryGetObject(out object value)
    public readonly bool TryGetNumber<T>(out T value) where T : struct, INumberBase<T>
    public bool TryGetValue<T>(out T value)
}
```

</details>

### Check the TOML type

`TomlDocumentNode.ValueType` can be used to check the TOML type being held.

```csharp
public enum TomlValueType
{
    Key = -1, // This is for internal use only.
    Empty = 0, // Rarely used.
    String = 1,
    Integer = 2,
    Float = 3,
    Boolean = 4,
    OffsetDateTime = 5,
    LocalDateTime = 6,
    LocalDate = 7,
    LocalTime = 8,
    Array = 9,
    Table = 10, // Rarely used.
    InlineTable = 11, // Rarely used.
}
```

`ToDictionary` method is available as an API to convert from `TomlDocument` to `IDictionary<TKey, TValue>`.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);

var dict = document.ToDictionary<object, object>();
```

TOML v1.1.0 features overview
---

TOML v1.1.0 is the default (`TomlSpec.Version110`), so all of the following features are enabled with `CsTomlSerializerOptions.Default`.
To parse strictly as TOML v1.0.0, use `TomlSpec.Version100`. Each feature can also be enabled individually.

```csharp
// TOML v1.0.0
var options = CsTomlSerializerOptions.Default with
{
    Spec = TomlSpec.Version100
};

// Or enable features individually (features that are not set stay disabled)
var options = CsTomlSerializerOptions.Default with
{
    Spec = new ()
    {
        AllowTrailingCommaInInlineTables = true,
        AllowSecondsOmissionInTime = true,
    }
};

var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText, options);
```

### AllowNewlinesInInlineTables

This feature permits newline characters after key/value pairs within inline tables.  
For example:

```toml
name = { 
    first = "CsToml", 
    last = "prozolic" }
```

### AllowTrailingCommaInInlineTables

This feature supports an optional trailing comma after the last key/value pair in inline tables.  
For example:

```toml
name = {  first = "CsToml",  last = "prozolic", }
```

### AllowSecondsOmissionInTime

This feature makes the seconds component optional in both Date-Time and Time values. Previously, time specifications required hours, minutes, and seconds. With this feature enabled, you can use shortened time formats like `12:30` instead of requiring `12:30:00`.  
For example:

```toml
without-seconds-1 = 13:37
without-seconds-2 = 1979-05-27 07:32Z
without-seconds-3 = 1979-05-27 07:32-07:00
without-seconds-4 = 1979-05-27T07:32
```

### SupportsEscapeSequenceE

This feature provides support for the `\e` escape sequence as a shorthand for the escape character (ASCII code 27).  
For example:

```toml
key = "\e There is no escape! \e"
```

### SupportsEscapeSequenceX

This feature provides support for hexadecimal escape notation (`\x00`) in basic strings.  
For example:

```toml
name = "this is \x43\x73\x54\x6f\x6d\x6c"
```

Unofficial extension features overview
---

This is an *unofficial extension* to the TOML specification and may not be supported by all TOML parsers.
Each feature can be enabled individually via `CsTomlSerializerOptions.Spec`.
Because `new TomlSpec { ... }` starts with every feature disabled, use `with` on `TomlSpec.Version110` to keep the TOML v1.1.0 features.

```csharp
var options = CsTomlSerializerOptions.Default with
{
    Spec = TomlSpec.Version110 with { AllowUnicodeInBareKeys = true }
};
```

### AllowUnicodeInBareKeys

This feature enables the use of Unicode characters (non-ASCII) in unquoted (bare) keys. This allows you to use characters from non-English scripts directly in key names without requiring quotation marks.  
For example:

```toml
€ = 'Euro'
😂 = ""rofl""
a‍b = ""zwj""
ÅÅ = ""U+00C5 U+0041 U+030A""
あイ宇絵ォ = ""Japanese""
```

Extensions (`CsToml.Extensions`)
---

`CsToml.Extensions` provides APIs to serialize and deserialize Toml files on disk.

```csharp
// deserialize from TOML File
var document = CsTomlFileSerializer.Deserialize<TomlDocument>("test.toml");
var document2 = await CsTomlFileSerializer.DeserializeAsync<TomlDocument>("test.toml");

// serialize To TOML File
CsTomlFileSerializer.Serialize("test.toml", document);
await CsTomlFileSerializer.SerializeAsync("test.toml", document);
```

`CsTomlFileSerializer.Deserialize` and `CsTomlFileSerializer.DeserializeAsync` deserialize UTF8 strings in TOML files into `TomlDocument`.
`CsTomlFileSerializer.Serialize` and `CsTomlFileSerializer.SerializeAsync` serialize the UTF8 string of `TomlDocument` to the TOML file.  

By default, a `FormatException` will be thrown if the file extension is not `.toml`.
If you want to relax the file extension restriction, please use the overload that accepts `TomlFileExtensionPolicy.Relaxed`.
This overload will be available starting from v1.8.3. 

```csharp
public partial class CsTomlFileSerializer
{
    public static T Deserialize<T>(string tomlFilePath, CsTomlSerializerOptions? options = null);
    public static T Deserialize<T>(string tomlFilePath, CsTomlSerializerOptions? options, TomlFileExtensionPolicy extensionPolicy);
    public static ValueTask<T> DeserializeAsync<T>(string tomlFilePath, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default);
    public static ValueTask<T> DeserializeAsync<T>(string tomlFilePath, CsTomlSerializerOptions? options, TomlFileExtensionPolicy extensionPolicy, bool configureAwait = false, CancellationToken cancellationToken = default);
    public static void Serialize<T>(string tomlFilePath, T value, CsTomlSerializerOptions? options = null);
    public static void Serialize<T>(string tomlFilePath, T value, CsTomlSerializerOptions? options, TomlFileExtensionPolicy extensionPolicy);
    public static ValueTask SerializeAsync<T>(string tomlFilePath, T value, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default);
    public static ValueTask SerializeAsync<T>(string tomlFilePath, T value, CsTomlSerializerOptions? options, TomlFileExtensionPolicy extensionPolicy, bool configureAwait = false, CancellationToken cancellationToken = default);
}

public enum TomlFileExtensionPolicy
{
    Strict = 0,
    Relaxed = 1
}
```

`CsToml.Extensions` uses [Cysharp/NativeMemoryArray](https://github.com/Cysharp/NativeMemoryArray) as a third party library.

Microsoft.Extensions.Configuration extensions (`CsToml.Extensions.Configuration`)
---

`CsToml.Extensions.Configuration` provides a configuration provider for `Microsoft.Extensions.Configuration` that reads TOML files or streams. Basically, the usage and options are the same as for [File configuration provider in .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration-providers).

```csharp
namespace CsToml.Extensions.Configuration;

// ConfigurationBuilder
var conf = new ConfigurationBuilder().AddTomlFile("test.toml").Build();

// Blazor Web App 
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddTomlFile("test.toml");
var app = builder.Build();

using var fs = new FileStream("test.toml", FileMode.Open);
builder.Configuration.AddTomlStream(fs);

// Blazor WebAssembly
var httpClient = new HttpClient{ BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) };

var toml = await httpClient.GetByteArrayAsync("test.toml");
var ms = new MemoryStream(toml);
builder.Configuration.AddTomlStream(ms);
```

```csharp
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, string path);
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, string path, bool optional);
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, string path, bool optional, bool reloadOnChange);
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, Microsoft.Extensions.FileProviders.IFileProvider? provider, string path, bool optional, bool reloadOnChange);
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, Microsoft.Extensions.FileProviders.IFileProvider? provider, string path, bool optional, bool reloadOnChange, CsTomlSerializerOptions? serializerOptions);
public static IConfigurationBuilder AddTomlFile(this IConfigurationBuilder builder, Action<TomlFileConfigurationSource> configureSource);
public static IConfigurationBuilder AddTomlStream(this IConfigurationBuilder builder, System.IO.Stream stream);
public static IConfigurationBuilder AddTomlStream(this IConfigurationBuilder builder, System.IO.Stream stream, CsTomlSerializerOptions? serializerOptions);
```

UnitTest
---

Please note that we are using the TOML files located in the ['tests/' directory of the ‘toml-test repository (MIT License)’](https://github.com/toml-lang/toml-test/tree/master/tests) for some of our unit tests.
The location is [here](https://github.com/prozolic/CsToml/tree/main/tests/CsToml.Tests/toml-test).

License
---

MIT License. Some code is implemented based on [dotnet/runtime](https://github.com/dotnet/runtime), Please check the original license.

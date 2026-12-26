CsToml - TOML Parser/Serializer for .NET
===

[![MIT License](https://img.shields.io/github/license/prozolic/CsToml)](LICENSE)
[![CsToml](https://img.shields.io/nuget/v/CsToml?label=nuget%20CsToml)](https://www.nuget.org/packages/CsToml)
[![CsToml.Extensions](https://img.shields.io/nuget/v/CsToml.Extensions?label=nuget%20CsToml.Extensions)](https://www.nuget.org/packages/CsToml.Extensions)
[![CsToml.Extensions.Configuration](https://img.shields.io/nuget/v/CsToml.Extensions.Configuration?label=nuget%20CsToml.Extensions.Configuration)](https://www.nuget.org/packages/CsToml.Extensions.Configuration)
[![CsToml.Generator](https://img.shields.io/nuget/v/CsToml.Generator?label=nuget%20CsToml.Generator)](https://www.nuget.org/packages/CsToml.Generator/)

CsToml is a fast, low allocation [TOML](https://toml.io/en/) parser and serializer for .NET. You can try it in the [Playground](https://cstoml-playground.prozolic.workers.dev/).

![Parse TOML](https://raw.githubusercontent.com/prozolic/CsToml/main/img/benchmark_parse.png)
![Serialize/Deserialize TOML](https://raw.githubusercontent.com/prozolic/CsToml/main/img/benchmark_serialization-deserialization.png)

> These benchmarks compare CsToml with other .NET TOML libraries on .NET 10 and .NET 11.
> See [Performance](#performance) for what is measured and how to reproduce the results.

CsToml has the following features.

- It supports [TOML v1.1.0](https://toml.io/en/v1.1.0) (default) and [TOML v1.0.0](https://toml.io/en/v1.0.0).
- .NET 10 and .NET 11 are supported.
- Parsing is performed using byte sequences instead of `string`.
- Bytes are read and written directly through `System.Buffers` types (`IBufferWriter<byte>`, `ReadOnlySequence<byte>`), so it allocates little memory and runs fast.
- Buffers are rented from `ArrayPool<T>` to reduce allocations.
- Core APIs are compatible with Native AOT.
- Deserialization passes all [toml-test](https://github.com/toml-lang/toml-test/tree/master/tests) cases for TOML v1.0.0 and v1.1.0.
- The serialization interface and implementation are influenced by [MemoryPack](https://github.com/Cysharp/MemoryPack) and [VYaml](https://github.com/hadashiA/VYaml).

Table of Contents
---

* [Installation](#installation)
* [Quick Start](#quick-start)
* [Serialize and deserialize custom class/struct/record/record struct (CsToml.Generator)](#serialize-and-deserialize-custom-classstructrecordrecord-struct-cstomlgenerator)
* [Built-in support type](#built-in-support-type)
* [Customize Formatter](#customize-formatter)
* [Deserialize API](#deserialize-api)
* [Serialize API](#serialize-api)
* [Other Deserialize/Serialize APIs](#other-deserializeserialize-apis)
* [TomlDocument class](#tomldocument-class)
* [Deserialize/Serialize options (CsTomlSerializerOptions)](#deserializeserialize-options-cstomlserializeroptions)
* [TOML v1.1.0 features overview](#toml-v110-features-overview)
* [Unofficial extension features overview](#unofficial-extension-features-overview)
* [Extensions (CsToml.Extensions)](#extensions-cstomlextensions)
* [Microsoft.Extensions.Configuration extensions (CsToml.Extensions.Configuration)](#microsoftextensionsconfiguration-extensions-cstomlextensionsconfiguration)
* [Limitations](#limitations)
* [Breaking changes in v1.9.0](#breaking-changes-in-v190)
* [Performance](#performance)
* [UnitTest](#unittest)
* [License](#license)

Installation
---

> [!IMPORTANT]
> The official release version is v1.1.0 or higher. Versions earlier than v1.1.0 are deprecated.

This library is distributed via NuGet. We target .NET 10 and .NET 11.

| Package | Description |
|---|---|
| [CsToml](https://www.nuget.org/packages/CsToml/) | The core library. It provides the TOML parser, the serializer and `TomlDocument`. |
| [CsToml.Generator](https://www.nuget.org/packages/CsToml.Generator/) | A source generator that creates code to serialize and deserialize your custom types marked with `[TomlSerializedObject]`. We recommend installing it together with CsToml. |
| [CsToml.Extensions](https://www.nuget.org/packages/CsToml.Extensions/) | APIs to serialize to and deserialize from a TOML file path. |
| [CsToml.Extensions.Configuration](https://www.nuget.org/packages/CsToml.Extensions.Configuration/) | A configuration provider for `Microsoft.Extensions.Configuration` that reads TOML files or streams. |

```bash
dotnet add package CsToml
dotnet add package CsToml.Generator
dotnet add package CsToml.Extensions
dotnet add package CsToml.Extensions.Configuration
```

Quick Start
---

`CsTomlSerializer.Deserialize<T>` method supports `ReadOnlySpan<byte>`, `ReadOnlySequence<byte>` and `Stream`.
`CsTomlSerializer.Serialize<T>` method returns a `ByteMemoryResult`, or writes to an `IBufferWriter<byte>` or a `Stream`.

Parse TOML text and read its values.

```csharp
using CsToml;

var document = CsTomlSerializer.Deserialize<TomlDocument>("""
title = "Quick Start"

[server]
port = 8080
"""u8);

string title = document.RootNode["title"u8].GetString(); // Quick Start
long port = document.RootNode["server"u8]["port"u8].GetInt64(); // 8080

// Serialize the document back to TOML.
using var result = CsTomlSerializer.Serialize(document);

// Use these only before the result is disposed.
var utf8Span = result.ByteSpan;
var utf8Memory = result.ByteMemory;
```

Deserializing to `TomlDocument` keeps the TOML structure, so you can read values from it and serialize it back.  
For more information about the `TomlDocument` class, see [TomlDocument class](#tomldocument-class).

Serialize and deserialize your own class. This requires the `CsToml.Generator` package.

```csharp
using CsToml;
using System.Text;

var config = new ServerConfig { Host = "localhost", Port = 8080 };

using var result = CsTomlSerializer.Serialize(config);
Console.WriteLine(Encoding.UTF8.GetString(result.ByteSpan));

// Deserialize the TOML back to ServerConfig.
var config2 = CsTomlSerializer.Deserialize<ServerConfig>(result.ByteSpan);

[TomlSerializedObject]
public partial class ServerConfig
{
    [TomlValueOnSerialized]
    public string Host { get; set; } = "";

    [TomlValueOnSerialized]
    public int Port { get; set; }
}
```

The output is as follows.

```toml
Host = "localhost"
Port = 8080
```

Serialize and deserialize custom `class`/`struct`/`record`/`record struct` (`CsToml.Generator`)
---

Add the `[TomlSerializedObject]` attribute and the `partial` keyword to the `class`, `struct`, `record` or `record struct` you want to serialize. Then add `[TomlValueOnSerialized]` to each property you want to include.  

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

<details><summary>Generated code (ConsoleApp.CsTomlClass_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable CS0219 // The variable 'variable' is assigned but its value is never used
#pragma warning disable CS0184 // The given expression is never of the provided type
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
                writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                options.Resolver.GetFormatter<int[]>()!.Serialize(ref writer, target.Array, options);
                writer.EndCurrentState();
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
                writer.BeginCurrentState(TomlValueState.ArrayOfTable);
                options.Resolver.GetFormatter<int[]>()!.Serialize(ref writer, target.Array, options);
                writer.EndCurrentState();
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

<details><summary>Generated code (ConsoleApp.TableClass_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable CS0219 // The variable 'variable' is assigned but its value is never used
#pragma warning disable CS0184 // The given expression is never of the provided type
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
        TomlValueFormatterResolver.Register<TableClass?, TomlSerializedObjectFormatter<TableClass>>();
    }
}
```

</details>

<details><summary>Generated code (CsTomlKeyCache_generated.g.cs)</summary>

```csharp
// <auto-generated> This .cs file is generated by CsToml.Generator. </auto-generated>
#nullable enable
#pragma warning disable

using System.ComponentModel;
using System.Collections.Immutable;

namespace CsToml;

[global::Microsoft.CodeAnalysis.Embedded]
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

The `NamingConvention` property of `[TomlSerializedObject]` can be used to configure automatic naming conversion between property names and TOML keys during serialization and deserialization.    
For example, when `TomlNamingConvention.CamelCase` is set, the property name `MyProperty` is converted to the TOML key `myProperty`.
This conversion applies to custom types marked with `[TomlSerializedObject]`.

```csharp
[TomlSerializedObject(NamingConvention = TomlNamingConvention.CamelCase)]
internal partial class TypeCamelCase
{
    [TomlValueOnSerialized]
    public string? MyProperty { get; set; }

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

| `TomlNamingConvention` | TOML key |
|---|---|
| `None` | `MyProperty` (no conversion) |
| `LowerCase` | `myproperty` |
| `UpperCase` | `MYPROPERTY` |
| `PascalCase` | `MyProperty` |
| `CamelCase` | `myProperty` |
| `SnakeCase` | `my_property` |
| `KebabCase` | `my-property` |
| `ScreamingSnakeCase` | `MY_PROPERTY` |
| `ScreamingKebabCase` | `MY-PROPERTY` |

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

Mark each public instance property you want to serialize with `[TomlValueOnSerialized]`.
The property name is used as the key in the TOML document.

```csharp
[TomlSerializedObject]
public partial class CsTomlClass
{
    [TomlValueOnSerialized]
    public string? Key { get; set; }
}
```

This is serialized as follows:

```toml
Key = "value"
```

The key name can also be changed with `[TomlValueOnSerialized(AliasName = "XXXXXX")]`.

```csharp
[TomlSerializedObject]
public partial class CsTomlClass
{
    [TomlValueOnSerialized(AliasName = "alias")]
    public string? Key { get; set; }
}
```

This is serialized as follows:

```toml
alias = "value"
```

In `CsToml.Generator` v1.3.0 and later versions, read-only properties (those without setters or with private setters) can also be deserialized if a constructor has a matching parameter (see [Constructors](#constructors)).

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

In v1.7.4 and later versions, the `NullHandling` property of `[TomlValueOnSerialized]` can be used to configure how individual properties handle null values.
It applies to nullable types (nullable reference types or `Nullable<T>`).

* `TomlNullHandling.Error` (default): works the same as not setting `NullHandling`, so the property follows [`SerializeOptions.DefaultNullHandling`](#serializeoptionsdefaultnullhandling). With the default options, serialization throws an error if the property is null.
* `TomlNullHandling.Ignore`: the property is skipped during serialization if it is null.

```csharp
[TomlSerializedObject]
internal partial class TypeNullBehaviorMixed
{
    [TomlValueOnSerialized]
    public string Name { get; set; } = "Default";

    // Skipped if it is null.
    [TomlValueOnSerialized(NullHandling = TomlNullHandling.Ignore)]
    public string? SkippableField { get; set; }

    // Follows SerializeOptions.DefaultNullHandling.
    [TomlValueOnSerialized]
    public string? NonSkippableField { get; set; }
}
```

### Constructors

`CsToml.Generator` supports both parameterized and non-parameterized constructors. The choice of constructor is subject to the following rules.

* Non-public constructors are ignored.
* If there is no explicit constructor, the parameterless constructor is used.
* A parameterized constructor can be used only if every parameter matches a `[TomlValueOnSerialized]` property with the same type and the same name (case-insensitive).
* If several parameterized constructors can be used, the one with the most parameters is chosen.
* If no parameterized constructor can be used, the parameterless constructor is used. If there is none, `CsTomlError009` is reported.

```csharp
[TomlSerializedObject]
internal partial class Constructor(string str) // A primary constructor also works.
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

    // This constructor is used because it has the most parameters.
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
    // This parameterized constructor is used.
    public Constructor3(string str, long intValue)
    {
        Str = str;
        IntValue = intValue;
    }

    [TomlValueOnSerialized]
    public string Str { get; }

    [TomlValueOnSerialized]
    public long IntValue { get; }
}
```

### Union types (.NET 11 / C# 15)

In `CsToml.Generator` v1.9.0 and later versions, .NET 11 / C# 15 union types are supported:

* `union` declarations
* custom union types marked with `[System.Runtime.CompilerServices.Union]` (including the `TryGetValue`/`HasValue` pattern)
* union member provider types (a nested `IUnionMembers` interface with static `Create` methods that the union implements)

A union is always deserialized/serialized as one case type `T`, declared with `[TomlUnion<T>]`. In this README, this is called pinning the union to `T`.

The TOML output is the plain `T` value with no trace of the union. A union pinned to a POCO looks exactly like that POCO, and a union pinned to `long` looks like an integer.

The generator does not change the union type itself, so it does not need to be `partial`. Instead, for a union with `[TomlUnion<T>]` on its type, it generates an internal `ITomlValueFormatter<TUnion>` class named `CsToml.Generated.{namespace}.{TypeName}Formatter`.
For a union in the global namespace, the name is `CsToml.Generated.{TypeName}Formatter`.

```csharp
[TomlUnion<long>]
public union IntOrText(long, string);

[TomlSerializedObject]
public partial class Setting
{
    [TomlValueOnSerialized]
    public IntOrText Num { get; set; }
}
```

```csharp
var setting = new Setting() { Num = 123L };
using var bytes = CsTomlSerializer.Serialize(setting);
// Num = 123
```

`[TomlUnion<T>]` can be applied in two places.

* On the union type: every use of the union (as a member, in a collection or as a nullable value) uses `T`. This is required for unions that appear anywhere other than as a direct `[TomlValueOnSerialized]` property.
* On a `[TomlValueOnSerialized]` property whose type is the union: only that member uses `T`, overriding a type-level attribute if present.

The member-level attribute is the only way to pin the following unions:

* a union defined in another assembly without `[TomlUnion<T>]`
* a generic union
* a union nested in a generic type

Putting the attribute on a generic union, or on a union nested in a generic type, is reported as `CsTomlError015`.
The member-level attribute does not apply to a union inside another type, so these unions cannot be used inside `List<U>`, `U[]` or `U?`.

A union reachable from a `[TomlValueOnSerialized]` member without any `[TomlUnion<T>]` is reported as `CsTomlError011`; `T` must be one of the union's case types (`CsTomlError012`). A member-level attribute on a property whose type merely wraps a union (`List<U>`, `U[]`, `U?`) is reported as `CsTomlError017`; use the type-level attribute for those.

* A union used as a `[TomlValueOnSerialized]` member needs no setup. The parent type's generated code registers the union formatter (or uses it directly for a member-level attribute). It also registers the formatters that the pinned case needs. On Native AOT, this is the only way CsToml can find the formatters for enum and collection case types.
* To serialize or deserialize a union directly (not as a member), call the generated `{TypeName}Formatter.Register()` once at startup. `Register()` is generated only when `[TomlUnion<T>]` is on the union type itself. If you register your own `ITomlValueFormatter<TUnion>` first, yours is used, and no warning is shown.

```csharp
[TomlUnion<long>]
public union StandaloneIntOrText(long, string);
```

```csharp
CsToml.Generated.StandaloneIntOrTextFormatter.Register(); // once at startup
using var bytes = CsTomlSerializer.SerializeValueType(new StandaloneIntOrText(42L)); // 42
```

Serialization semantics:

* If the union holds a case other than `T` (or no value at all), `CsTomlSerializer.Serialize` throws `CsTomlSerializeException`, with the original `CsTomlException` as `InnerException`.
* Deserializing a missing key returns `default` (a valueless union, or `null` for class unions).
* `TryGetValue(out T)` is preferred over the boxed `Value` property when the union declares it.

#### Unions from other libraries

You can also use a union type from another library, even if that library does not use CsToml.

You cannot add `[TomlUnion<T>]` to a type you do not own, so add it to your property instead.
The type of the property must be the union itself.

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

If `T` is not a [built-in type](#built-in-support-type) or a `[TomlSerializedObject]` type, you also need to register a formatter for `T`. See [Customize Formatter](#customize-formatter).

In a `[TomlSerializedObject]` type, you cannot use a union from another library inside another type, such as `List<LibIntOrText>`, `LibIntOrText[]` or `LibIntOrText?`.

* If you add `[TomlUnion<T>]` to the property, the generator reports `CsTomlError017`, because the attribute does not apply to the union inside.
* If you do not add it, the generator reports `CsTomlError011`, even if you register your own formatter.

If you own the union type, put `[TomlUnion<T>]` on the union type. Then you can use it inside other types.

You can still serialize or deserialize a type like `List<LibIntOrText>` directly, for example with `CsTomlSerializer.SerializeValueType`.
To do this, write an `ITomlValueFormatter<LibIntOrText>` and register it with `TomlValueFormatterResolver.Register`.

Built-in support type
---

These types can be serialized/deserialized by default as properties of custom `class`/`struct`/`record`/`record struct`.

* .NET built-in types (`bool`, `long`, `double`, `string`, etc.)
* `DateTime`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, `TimeSpan`
* `Enum`, `Half`, `Int128`, `UInt128`, `BigInteger`, `BitArray`
* `Uri`, `Version`, `Guid`, `Type`, `Nullable<>`, `StringBuilder`, `Complex`, `Lazy<>`
* .NET 11 and later only: `BFloat16`, `Decimal32`, `Decimal64`, `Decimal128`, `Complex<T>` (`T` is `float`, `double`, `Half`, `BFloat16`, `Decimal32`, `Decimal64` or `Decimal128`)
* `T[]`, `Memory<>`, `ReadOnlyMemory<>`
* `List<>`, `Stack<>`, `HashSet<>`, `SortedSet<>`, `Queue<>`, `PriorityQueue<,>`, `LinkedList<>`, `ReadOnlyCollection<>`, `BlockingCollection<>`, `SortedList<,>`
* `ConcurrentQueue<>`, `ConcurrentStack<>`, `ConcurrentBag<>`, `ConcurrentDictionary<,>`
* `IEnumerable<>`, `ICollection<>`, `IReadOnlyCollection<>`, `IList<>`, `IReadOnlyList<>`, `ISet<>`, `IReadOnlySet<>`
* `Dictionary<,>`, `ReadOnlyDictionary<,>`, `SortedDictionary<,>`, `IDictionary<,>`, `IReadOnlyDictionary<,>`, `ILookup<,>`, `IGrouping<,>`
* `ArrayList`, `Hashtable`
* `KeyValuePair<,>`, `Tuple<,...>`, `ValueTuple<,...>`
* `OrderedDictionary<,>`, `ReadOnlySet<>`
* `ImmutableArray<>`, `ImmutableList<>`, `ImmutableStack<>`, `ImmutableQueue<>`, `ImmutableHashSet<>`, `ImmutableSortedSet<>`, `ImmutableDictionary<,>`, `ImmutableSortedDictionary<,>`
* `IImmutableList<>`, `IImmutableStack<>`, `IImmutableQueue<>`, `IImmutableSet<>`, `IImmutableDictionary<,>`
* `FrozenSet<>`, `FrozenDictionary<,>`

### Type conversion

In v1.9.0 and later versions, built-in scalar types (such as `int`, `string`, `bool` and `DateOnly`) are deserialized only from their matching TOML type. This also applies to collections read from a TOML array.

A value of another TOML type is not converted.
For example, the TOML string `"123"` cannot be deserialized to `int`, and the TOML integer `123` cannot be deserialized to `string`.

In this case, `CsTomlException` is thrown. `CsTomlSerializer.Deserialize<T>` wraps it in a `CsTomlSerializeException`, with the original exception as `InnerException`.

The rules for specific types are as follows.

* A TOML integer can also be deserialized to a floating-point type (`double`, `float`, `Half`, `decimal`, and so on).
* `DateOnly` accepts only a local date.
* `TimeOnly` accepts only a local time.
* `char` (a UTF-16 code unit), `TimeSpan` (in ticks), `BigInteger`, `Int128` and `UInt128` are deserialized from a TOML integer.
* `Enum` (by member name), `Guid`, `Uri`, `Version`, `Type` and `StringBuilder` are deserialized from a TOML string.
* `Complex` and `Complex<T>` are deserialized from a TOML array of two numbers.
* `Nullable<T>` returns null only when there is no value. For a value of another TOML type, it throws in the same way as `T`.

In v1.8.6 or earlier, a value was converted to another type when possible (for example, `"123"` to `int`, `1` to `bool`, `3.5` to `long`, and a local date-time to `DateOnly`). `Nullable<T>` returned null when the value could not be converted.

`DateTime` and `DateTimeOffset` also accept other kinds of TOML date-time:

* `DateTime` accepts a local date-time and a local date (as midnight). Both are returned with `DateTimeKind.Unspecified`. It also accepts an offset date-time and converts it to UTC (`DateTimeKind.Utc`).
* `DateTimeOffset` accepts an offset date-time. It also accepts a local date-time or a local date, and gives it the offset of the machine's local time zone.

A `DateTime` with `DateTimeKind.Utc` is serialized as an offset date-time that ends with `Z`. A `DateTime` of any other kind is serialized as a local date-time.

Customize Formatter
---

`ITomlValueFormatter<T>` is an interface that customizes the serialization and deserialization behavior of a particular type.
Implement it to use types that CsToml does not support by default as `[TomlValueOnSerialized]` properties.

For example, here is a `Custom` struct and a formatter for it.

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
using CsToml;
using CsToml.Formatter;
using CsToml.Values;

public class CustomFormatter : ITomlValueFormatter<Custom>
{
    public Custom Deserialize(ref TomlDocumentNode rootNode, CsTomlSerializerOptions options)
    {
        if (!rootNode.HasValue)
        {
            return default;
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

You can then use `Custom` as the type of a `[TomlValueOnSerialized]` property.

```csharp
[TomlSerializedObject]
public partial class Sample
{
    [TomlValueOnSerialized]
    public Custom Key { get; set; }
}
```

You need to register your custom formatter with `TomlValueFormatterResolver.Register`. If a formatter is registered more than once for the same type, the first one is used. A built-in formatter cannot be replaced.

```csharp
using CsToml.Formatter.Resolver;

TomlValueFormatterResolver.Register(new CustomFormatter()); // Register the custom formatter.

var sample = CsTomlSerializer.Deserialize<Sample>(@"Key = 12345"u8);
```

Deserialize API
---

`Deserialize` has overloads for `ReadOnlySpan<byte>`, `ReadOnlySequence<byte>` and `Stream`.
The second argument is `CsTomlSerializerOptions`, which is optional in `CsTomlSerializer.Deserialize`.
It controls options such as `Spec` and `MaxDepth` (see [CsTomlSerializerOptions](#deserializeserialize-options-cstomlserializeroptions)).  

```csharp
T Deserialize<T>(ReadOnlySpan<byte> tomlText, CsTomlSerializerOptions? options = null)
T Deserialize<T>(ReadOnlySequence<byte> tomlSequence, CsTomlSerializerOptions? options = null)
T Deserialize<T>(Stream stream, CsTomlSerializerOptions? options = null)
ValueTask<T> DeserializeAsync<T>(Stream stream, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default)
```

The asynchronous API is `CsTomlSerializer.DeserializeAsync`. It accepts only a `Stream`.

```csharp
var ms = new MemoryStream(tomlText.ToArray()); // A FileStream can also be used.
var document = await CsTomlSerializer.DeserializeAsync<TomlDocument>(ms);
```

To keep the TOML structure, deserialize to `TomlDocument`.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
```

You can also deserialize into `dynamic` or `IDictionary<object, object>`, not only into custom classes with the `[TomlSerializedObject]` attribute.

```csharp
// With dynamic, the result is an IDictionary<object, object>
var dict = CsTomlSerializer.Deserialize<dynamic>(tomlText);
var dict2 = CsTomlSerializer.Deserialize<IDictionary<object, object>>(tomlText);
```

If a syntax error is found during deserialization, a `CsTomlSerializeException` is thrown after the whole document has been read.
Each error is in `CsTomlSerializeException.ParseExceptions`.

```csharp
var tomlText = "\nkey = \"value\"\nnumber = \"Error\n"u8;

try
{
    // throws CsTomlSerializeException
    var error = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
}
catch (CsTomlSerializeException ctse)
{
    foreach (var cte in ctse.ParseExceptions!)
    {
        // A syntax error (CsTomlException) was thrown while parsing line 3.
        var e = cte.InnerException;         // CsToml.Error.CsTomlException: Escape characters 10 were included.
        var lineNumber = cte.LineNumber;
    }
}
```

Serialize API
---

`Serialize` has three overloads, and `SerializeAsync` is the asynchronous version.

```csharp
ByteMemoryResult Serialize<T>(T target, CsTomlSerializerOptions? options = null)
void Serialize<T>(IBufferWriter<byte> bufferWriter, T target, CsTomlSerializerOptions? options = null)
void Serialize<T>(Stream stream, T value, CsTomlSerializerOptions? options = null)
ValueTask SerializeAsync<T>(Stream stream, T value, CsTomlSerializerOptions? options = null, bool configureAwait = false, CancellationToken cancellationToken = default)
```

The `IBufferWriter<byte>` overload writes directly into your buffer.
If you need a `Span<byte>` or `Memory<byte>`, use the overload that returns a `ByteMemoryResult`.
`ByteMemoryResult` uses a rented buffer, so dispose it after use (for example, with `using`).

```csharp
var bufferWriter = new ArrayBufferWriter<byte>();
CsTomlSerializer.Serialize(bufferWriter, document);

// Or get the result as a ByteMemoryResult.
using var result = CsTomlSerializer.Serialize(document);
Console.WriteLine(Encoding.UTF8.GetString(result.ByteSpan));
```

The asynchronous API is `CsTomlSerializer.SerializeAsync`. Like `DeserializeAsync`, it accepts only a `Stream`.

```csharp
var ms = new MemoryStream();
await CsTomlSerializer.SerializeAsync(ms, document);
Console.WriteLine(Encoding.UTF8.GetString(ms.ToArray()));
```

Other Deserialize/Serialize APIs
---

`CsTomlSerializer.DeserializeValueType<T>` reads a single TOML value (not a whole document) as `T`.  
`CsTomlSerializer.SerializeValueType<T>` writes a value as a single TOML value.  
Both support the types listed in [Built-in support type](#built-in-support-type).

When you read a value, only whitespace, newlines and comments are allowed after it. Anything else throws a `CsTomlException`.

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
var tomlInlineTableValue = CsTomlSerializer.DeserializeValueType<IDictionary<string, object>>("{ x = 1, y = 2, z = \"3\" }"u8);
var tomlTupleValue = CsTomlSerializer.DeserializeValueType<Tuple<string,string,string>>("[ \"red\", \"yellow\", \"green\" ]"u8);

using var serializedTomlValue1 = CsTomlSerializer.SerializeValueType(tomlIntValue);
// 1234
using var serializedTomlValue2 = CsTomlSerializer.SerializeValueType(tomlStringValue);
// "abc"
using var serializedTomlValue3 = CsTomlSerializer.SerializeValueType(tomlDateTimeValue);
// 2024-10-20T15:16:00
using var serializedTomlValue4 = CsTomlSerializer.SerializeValueType(tomlArrayValue);
// [ "red", "yellow", "green" ]
using var serializedTomlValue5 = CsTomlSerializer.SerializeValueType(tomlInlineTableValue);
// {x = 1, y = 2, z = "3"}
using var serializedTomlValue6 = CsTomlSerializer.SerializeValueType(tomlTupleValue);
// [ "red", "yellow", "green" ]
```

`TomlDocument` class
---

Use `TomlDocument` to keep the TOML structure when you parse.  
You get TOML values through the indexers of the `TomlDocument.RootNode` property.

If a key or an index does not exist, the indexer does not throw. It returns a node whose `HasValue` is false.
For such a node, methods such as `GetString` throw a `CsTomlException`, and the `TryGet` methods return false.

### Key/Value Pair

For example, take this key/value pair:

```TOML
key = "value"
```

You can retrieve the value as follows.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);
// this[ReadOnlySpan<byte> key]
TomlDocumentNode keyNode = document.RootNode["key"u8]; // fastest
var value = keyNode.GetString(); // value

// this[ReadOnlySpan<char> key]
TomlDocumentNode keyNode2 = document.RootNode["key"];
var value2 = keyNode2.GetString(); // value
```

The best performance is achieved with `ReadOnlySpan<byte>`.
`ReadOnlySpan<char>` is about 2 to 3 times slower because the key is converted from UTF-16 to UTF-8 first.

### TOML String

For example:

```TOML
key = "value"
```

You can retrieve the value as follows.

```csharp
string str = document.RootNode["key"u8].GetString();    // value
```

```csharp
if (document.RootNode["key"u8].TryGetString(out string? value))
{
    Console.WriteLine(value);   // value
}
```

### TOML Integer

For example:

```TOML
key = 1234
```

You can retrieve the value as follows.

```csharp
long value = document.RootNode["key"u8].GetInt64();     // 1234
```

```csharp
if (document.RootNode["key"u8].TryGetInt64(out long value))
{
    Console.WriteLine(value);   // 1234
}
```

You can also get a TOML integer as `double`. Any 64-bit integer works. If its absolute value is larger than 2^53, it is rounded to the nearest `double`, which is the same value you get from the TOML float `N.0`.

```csharp
double doubleValue = document.RootNode["key"u8].GetDouble();    // 1234
```

### TOML Float

For example:

```TOML
key = 3.1415
```

You can retrieve the value as follows.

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

You can retrieve the value as follows.

```csharp
bool value = document.RootNode["key"u8].GetBool();  // true
```

```csharp
if (document.RootNode["key"u8].TryGetBool(out bool value))
{
    Console.WriteLine(value);   // True
}
```

### TOML Offset Date-Time

For example:

```TOML
key = 1979-05-27T07:32:00Z
```

You can retrieve the value as follows.

```csharp
DateTimeOffset value = document.RootNode["key"u8].GetDateTimeOffset();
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

You can retrieve the value as follows.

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

You can retrieve the value as follows.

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

You can retrieve the value as follows.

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

`GetArray` returns the elements as `TomlValue`. `TomlValue` holds a TOML value and has almost the same `Get`/`TryGet` methods as `TomlDocumentNode`. You can retrieve the values as follows.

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

You can retrieve the values in that table as follows.

```csharp
var value = document.RootNode["table"u8]["key"u8].GetString(); // "tablevalue"
```

### TOML Inline Table

For example:

```TOML
key = { int = 123, type.name = "inline table" }
```

You can retrieve the values in that table as follows.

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

You can get each table by its index. Index 0 is the first table, which is empty.

```csharp
var key1 = document.RootNode["array"u8]["of"u8]["tables"u8][1]["key"u8].GetString();            // "value"
var arrayIndex1 = document.RootNode["array"u8]["of"u8]["tables"u8][1]["array"u8][0].GetInt64(); // 1

var key2 = document.RootNode["array"u8]["of"u8]["tables"u8][2]["key"u8].GetString();            // "value2"
var arrayIndex2 = document.RootNode["array"u8]["of"u8]["tables"u8][2]["array"u8][0].GetInt64(); // 4
```

### Complex samples

```TOML
dotted.keys = "value"
configurations = [1, {key = [ { key2 = ["VALUE"]}]}]
```

```csharp
var dottedKeys = document.RootNode["dotted"u8]["keys"u8].GetString(); // "value"
var configurations = document.RootNode["configurations"u8][1]["key"u8][0]["key2"u8][0].GetString(); // "VALUE"
```

### TomlDocumentNode API

To retrieve primitive values from `TomlDocumentNode` and `TomlValue`, use the following APIs.
APIs with the `Get` prefix return the value on success and throw a `CsTomlException` on failure.
APIs with the `TryGet` prefix return true and set the out parameter on success, and return false on failure.

You can get each TOML value only as the type that matches its TOML type. For example, `GetString` fails for a TOML integer. There are two exceptions:

* A TOML integer can also be read with `GetDouble`.
* `GetObject` works for every TOML type.

`GetValue<T>` and `TryGetValue<T>` use the formatter for `T` instead. For built-in types, see [Type conversion](#type-conversion).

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

`TomlDocumentNode.GetValue<T>` converts the node to `T` with the formatters in `options.Resolver`. If it fails, it throws `CsTomlSerializeException`. If the node has no value, it does not throw. For example, `GetValue<int>` returns 0.

`TryGetValue<T>` returns false instead of throwing. It also returns false when the node has no value. `TomlValue` does not have these methods.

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

Use `TomlDocumentNode.ValueType` to check the TOML type of a node.

* A table returns `Empty`.
* An inline table returns `InlineTable` when you get it by key, and `Empty` when you get it from an array by index.
* A key or an index that does not exist also returns `Empty`, but its `HasValue` is false.

```csharp
public enum TomlValueType
{
    Key = -1, // This is for internal use only.
    Empty = 0, // A table node, or a node with no value.
    String = 1,
    Integer = 2,
    Float = 3,
    Boolean = 4,
    OffsetDateTime = 5,
    LocalDateTime = 6,
    LocalDate = 7,
    LocalTime = 8,
    Array = 9,
    Table = 10, // Returned only by TomlValue.Type.
    InlineTable = 11, // An inline table node.
}
```

### Enumerate keys and values

Use `foreach` to enumerate the keys and values of a table or an inline table.

```toml
[server]
host = "localhost"
port = 8080
```

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);

foreach (var (key, value) in document.RootNode["server"u8])
{
    Console.WriteLine($"{key.GetString()}: {value.ValueType}");
}
// host: String
// port: Integer
```

### Convert to a dictionary

The `ToDictionary<TKey, TValue>` method converts a `TomlDocument` to `IDictionary<TKey, TValue>`.

```csharp
var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText);

var dict = document.ToDictionary<object, object>();
```

Deserialize/Serialize options (`CsTomlSerializerOptions`)
---

If no options are passed, `CsTomlSerializerOptions.Default` is used.  
You can create custom `CsTomlSerializerOptions` from `CsTomlSerializerOptions.Default` with a `with` expression.

```csharp
var option = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new SerializeOptions { TableStyle = TomlTableStyle.Header }
};
```

### SerializeOptions.TableStyle

`SerializeOptions.TableStyle` configures whether a custom type with the `[TomlSerializedObject]` attribute or a dictionary type (`Dictionary<TKey, TValue>`, `IDictionary<TKey, TValue>`, etc.) is serialized as a TOML table or as an inline table.

* `TomlTableStyle.Default` (default): serialized as inline tables. In some cases, dotted keys (`Table.Key = "value"`) are used instead, for example when a class has only one property and its type has the `[TomlSerializedObject]` attribute.
* `TomlTableStyle.Header`: serialized as TOML tables.
* `TomlTableStyle.DottedKey`: has the same value as `TomlTableStyle.Default`, so the output is the same.

For example:

```csharp
// You can create custom options by using a with expression.
var option = CsTomlSerializerOptions.Default with
{
    SerializeOptions = new SerializeOptions { TableStyle = TomlTableStyle.Header }
};

var value = new CsTomlClass() {
    Key = "value", Number = 123, Array = [1, 2, 3], Value = "alias",
    Table = new TableClass() { Key = "kEY", Number = 123 }
};

using var serializedText = CsTomlSerializer.Serialize<CsTomlClass>(value, option);
```

With `TomlTableStyle.Default`, the output is as follows.

```toml
Key = "value"
Number = 123
alias = "alias"
Array = [ 1, 2, 3 ]
Table = {Key = "kEY", Number = 123}
```

With `TomlTableStyle.Header`, the output is as follows.

```toml
Key = "value"
Number = 123
alias = "alias"
Array = [ 1, 2, 3 ]
[Table]
Key = "kEY"
Number = 123
```

### SerializeOptions.ArrayStyle

`SerializeOptions.ArrayStyle` configures whether a collection (an array, `List<T>`, etc.) of types with the `[TomlSerializedObject]` attribute is serialized as an array of tables or as an array of inline tables.

* `TomlArrayStyle.Default` (default): serialized as arrays of inline tables.
* `TomlArrayStyle.Header`: serialized as arrays of tables.

A collection of types with a [custom formatter](#customize-formatter) is always written inline (`Key = [ ... ]`), even with `TomlArrayStyle.Header`.

For example:

```csharp
[TomlSerializedObject]
public partial class TomlArrayOfTableClass
{
    [TomlValueOnSerialized]
    public string? Name { get; set; }

    [TomlValueOnSerialized]
    public List<TableClass>? TableClassList { get; set; }
}
```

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

With `TomlArrayStyle.Default`, the output is as follows.

```toml
Name = "TomlArrayOfTableClass"
TableClassList = [ {Key = "This is table 1", Number = 1}, {Key = "This is table 2", Number = 2} ]
```

With `TomlArrayStyle.Header`, the output is as follows.

```toml
Name = "TomlArrayOfTableClass"
[[TableClassList]]
Key = "This is table 1"
Number = 1

[[TableClassList]]
Key = "This is table 2"
Number = 2

```

### SerializeOptions.DefaultNullHandling

In v1.7.4 and later versions, `SerializeOptions.DefaultNullHandling` configures the default null handling behavior during serialization.
It applies to properties with nullable reference types or `Nullable<T>` in custom types marked with `[TomlSerializedObject]`.

* `TomlNullHandling.Error` (default): serialization throws `CsTomlSerializeException` if any nullable property is null.
* `TomlNullHandling.Ignore`: properties are skipped during serialization if they are null.

This setting applies to all nullable properties. If `NullHandling` is also set on a property with `[TomlValueOnSerialized]`, it works as follows.

* `NullHandling = TomlNullHandling.Error`: the same as not setting it, so it cannot override `DefaultNullHandling = TomlNullHandling.Ignore`.
* `NullHandling = TomlNullHandling.Ignore`: the property is always skipped when it is null.

For example:

```csharp
[TomlSerializedObject]
internal partial class TypeNullBehaviorMixed
{
    [TomlValueOnSerialized]
    public string Name { get; set; } = "Default";

    // Skipped if it is null.
    [TomlValueOnSerialized(NullHandling = TomlNullHandling.Ignore)]
    public string? SkippableField { get; set; }

    // Follows SerializeOptions.DefaultNullHandling.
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

// Properties with null values are skipped during serialization (no error is thrown)
using var serializedText = CsTomlSerializer.Serialize(type, options);

var serializedTomlText = Encoding.UTF8.GetString(serializedText.ByteSpan);
// Name = "Mixed"
```

### Spec

`Spec` selects the TOML specification.

* `TomlSpec.Version110` (default): TOML v1.1.0.
* `TomlSpec.Version100`: TOML v1.0.0.

For details, see [TOML v1.1.0 features overview](#toml-v110-features-overview).

### MaxDepth

In v1.9.0 and later versions, `MaxDepth` limits how deeply tables and arrays can be nested when reading TOML.

* The default is 64, and the value must be greater than 0.
* Table headers and dotted keys also count toward the depth.
* TOML nested deeper than this causes a parse error, so untrusted input cannot overflow the stack. Raise `MaxDepth` only for trusted input.

```csharp
var options = CsTomlSerializerOptions.Default with
{
    MaxDepth = 128
};

var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText, options);
```

TOML v1.1.0 features overview
---

TOML v1.1.0 is the default (`TomlSpec.Version110`), so all of the following features are enabled with `CsTomlSerializerOptions.Default`.
To parse strictly as TOML v1.0.0, use `TomlSpec.Version100`.  
You can also enable each feature individually.

```csharp
// TOML v1.0.0
var options = CsTomlSerializerOptions.Default with
{
    Spec = TomlSpec.Version100
};

// Or enable features individually (features that are not set stay disabled)
var customOptions = CsTomlSerializerOptions.Default with
{
    Spec = new ()
    {
        AllowTrailingCommaInInlineTables = true,
        AllowSecondsOmissionInTime = true,
    }
};

var document = CsTomlSerializer.Deserialize<TomlDocument>(tomlText, options);
var document2 = CsTomlSerializer.Deserialize<TomlDocument>(tomlText, customOptions);
```

### AllowNewlinesInInlineTables

This feature allows newlines and comments inside inline tables, for example after `{`, after a key/value pair, or after a comma.  
For example:

```toml
name = {
    first = "CsToml",
    last = "prozolic" }
```

### AllowTrailingCommaInInlineTables

This feature allows a trailing comma after the last key/value pair in an inline table.  
For example:

```toml
name = { first = "CsToml", last = "prozolic", }
```

### AllowSecondsOmissionInTime

This feature makes the seconds component optional in both Date-Time and Time values. In TOML v1.0.0, times require hours, minutes, and seconds. With this feature enabled, you can write `12:30` instead of `12:30:00`.  
For example:

```toml
without-seconds-1 = 13:37
without-seconds-2 = 1979-05-27 07:32Z
without-seconds-3 = 1979-05-27 07:32-07:00
without-seconds-4 = 1979-05-27T07:32
```

### SupportsEscapeSequenceE

This feature adds the `\e` escape sequence for the escape character (U+001B).  
For example:

```toml
key = "\e There is no escape! \e"
```

### SupportsEscapeSequenceX

This feature adds the `\xHH` escape sequence (two hex digits) in basic strings.  
For example:

```toml
name = "this is \x43\x73\x54\x6f\x6d\x6c"
```

Unofficial extension features overview
---

> [!IMPORTANT]
> `AllowUnicodeInBareKeys` is an *unofficial extension* to the TOML specification, so other TOML parsers may not support it.

`AllowUnicodeInBareKeys` is turned off in both `TomlSpec.Version100` and `TomlSpec.Version110`. To turn it on, set it to `true` in `CsTomlSerializerOptions.Spec`.

`new TomlSpec { ... }` turns off every feature that you do not set, so use `with` on `TomlSpec.Version110` to keep the TOML v1.1.0 features.

```csharp
var options = CsTomlSerializerOptions.Default with
{
    Spec = TomlSpec.Version110 with { AllowUnicodeInBareKeys = true }
};
```

### AllowUnicodeInBareKeys

This feature allows non-ASCII Unicode characters in bare (unquoted) keys, so you can write keys in any script without quotes.  
For example:

```toml
€ = 'Euro'
😂 = "rofl"
a‍b = "zwj"
ÅÅ = "U+00C5 U+0041 U+030A"
あイ宇絵ォ = "Japanese"
```

Extensions (`CsToml.Extensions`)
---

`CsToml.Extensions` provides APIs to serialize and deserialize TOML files on disk.

```csharp
using CsToml;
using CsToml.Extensions;

// deserialize from a TOML file
var document = CsTomlFileSerializer.Deserialize<TomlDocument>("test.toml");
var document2 = await CsTomlFileSerializer.DeserializeAsync<TomlDocument>("test.toml");

// serialize to a TOML file
CsTomlFileSerializer.Serialize("test.toml", document);
await CsTomlFileSerializer.SerializeAsync("test.toml", document);
```

`CsTomlFileSerializer.Deserialize` and `CsTomlFileSerializer.DeserializeAsync` read a UTF-8 TOML file and deserialize it into `T` (for example, `TomlDocument`).
`CsTomlFileSerializer.Serialize` and `CsTomlFileSerializer.SerializeAsync` serialize `T` (for example, `TomlDocument`) and write it to a TOML file in UTF-8.  

By default, these methods throw a `FormatException` if the file extension is not `.toml`.

In v1.8.3 and later versions, you can allow other file extensions by passing `TomlFileExtensionPolicy.Relaxed` to an overload that takes a `TomlFileExtensionPolicy`.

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

`CsToml.Extensions` uses [Cysharp/NativeMemoryArray](https://github.com/Cysharp/NativeMemoryArray) as a third-party library.

Microsoft.Extensions.Configuration extensions (`CsToml.Extensions.Configuration`)
---

`CsToml.Extensions.Configuration` provides a configuration provider for `Microsoft.Extensions.Configuration` that reads TOML files or streams. Usage and options are the same as for the other [file configuration providers in .NET](https://learn.microsoft.com/en-us/dotnet/core/extensions/configuration-providers).

```csharp
using CsToml.Extensions.Configuration;
using Microsoft.Extensions.Configuration;

// ConfigurationBuilder
var conf = new ConfigurationBuilder().AddTomlFile("test.toml").Build();
```

```csharp
// Blazor Web App
var builder = WebApplication.CreateBuilder(args);

// Add a TOML file.
builder.Configuration.AddTomlFile("test.toml");

// Or add a stream.
using var fs = new FileStream("test.toml", FileMode.Open);
builder.Configuration.AddTomlStream(fs);

var app = builder.Build();
```

```csharp
// Blazor WebAssembly
var builder = WebAssemblyHostBuilder.CreateDefault(args);
var httpClient = new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) };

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

Limitations
---

This section lists the current limitations of CsToml.
Some of the items below are difficult to change because of the design of CsToml, so we do not plan to change those items at this time.

| When you... | Description |
|---|---|
| Deserialize TOML with missing keys | If a key is not in the TOML text, the property is set to the default value of its type (for example, `null` or `0`). The initial value of the property is not kept. To use your own default value, make the property nullable and set the value after deserialization. |
| Use a class that inherits properties | Only properties declared in the type itself are serialized and deserialized. Properties of a base class are ignored without a warning. |
| Handle a type mismatch error | If a value cannot be converted to the target type, `CsTomlSerializeException.ParseExceptions` is empty. The cause is in `InnerException`, without a line number. |
| Publish with Native AOT | Some generic types, arrays and enums cannot be passed directly to an API, for example `DeserializeValueType<Tuple<string, string, string>>`. Register the formatter first, for example `TomlValueFormatterResolver.Register(new TupleFormatter<string, string, string>())`. |
| Edit a `TomlDocument` | `TomlDocument` is read-only. You cannot add or change values. |
| Serialize a `TomlDocument` with comments | Only comments on their own line before a key or a table header are kept. Comments at the end of a line, inside an array or at the end of the file are not kept. |
| Serialize an array as the root | The root of a TOML document must be a table. If you pass an array or a collection such as `List<T>` to `Serialize<T>`, it throws `CsTomlSerializeException`. |
| Use large integers | A TOML integer must fit in a 64-bit signed integer. This also applies to `ulong`, `Int128`, `UInt128` and `BigInteger`. A larger value throws an exception. |

Breaking changes in v1.9.0
---

The following changes from v1.8.6 may require updates to your code. See the linked sections for details.

Update all CsToml packages to the same version. `CsToml.Generator` v1.8.6 does not work with `CsToml` v1.9.0.

| Change | v1.8.6 | v1.9.0 |
|---|---|---|
| [Default TOML specification](#spec) | TOML v1.0.0 | TOML v1.1.0 |
| Supported .NET versions | .NET 8, 9 and 10 | .NET 10 and 11 |
| [Type conversion](#type-conversion) | Converted when possible (for example, `"123"` to `int`) | Not converted |
| [`Get` and `TryGet` methods of `TomlDocumentNode` and `TomlValue`](#tomldocumentnode-api) (for example, `GetString`) | Converted when possible (for example, `GetString` on a TOML integer) | Not converted, except `GetDouble` on a TOML integer |
| [Deserialize an offset date-time to `DateTime`](#type-conversion) | The time is kept as written | Converted to UTC |
| [Deserialize a local date to `DateTime`](#type-conversion) | `DateTimeKind.Local` | `DateTimeKind.Unspecified` |
| [Serialize a UTC `DateTime`](#type-conversion) | Written without `Z` | Written with `Z` |
| Float that is too large (for example, `1e400`) | Read as `inf` | Parse error |
| Number that does not fit in the target type (for example, `999` to `byte`) | `OverflowException` | `CsTomlSerializeException` (`CsTomlException` in `DeserializeValueType<T>`) |
| [Text after the value in `DeserializeValueType<T>`](#other-deserializeserialize-apis) | Ignored | Error |
| [Serialize an array or a collection as the root](#limitations) | Written as invalid TOML | `CsTomlSerializeException` |
| [Return type of `GetArray` of `TomlDocumentNode` and `TomlValue`](#tomldocumentnode-api) | `ReadOnlyCollection` | `ImmutableArray` |
| [`CanGetValue`, `GetArrayValue`, `GetImmutableArray` and `GetNumber<T>` of `TomlDocumentNode` and `TomlValue`](#tomldocumentnode-api) | Available | Removed, including their `TryGet` versions |
| `GetTomlValue` of `TomlDocumentNode` | Available | Removed |
| `GetValue<T>` and `TryGetValue<T>` of `TomlValue` | Available | Removed |
| [`TryGetValue<T>` of a `TomlDocumentNode` without a value](#tomldocumentnode-api) | Returns true | Returns false |
| Key type when you use `foreach` on `TomlDocumentNode` | `TomlValue` | `TomlDocumentNode` |
| [Nesting depth limit (`MaxDepth`)](#maxdepth) | No limit | 64 levels by default |
| [`Serialize` method of custom formatters](#customize-formatter) | Has the `TBufferWriter` type parameter | No type parameter |
| [Buffer writer argument of the Serialize API](#serialize-api) | `ref TBufferWriter` | `IBufferWriter<byte>`. If the writer is a `struct`, it is copied, so your variable is not updated. |

Performance
---

The charts at the top of this README were made with [BenchmarkDotNet](https://github.com/dotnet/BenchmarkDotNet).
The benchmark code is in [sandbox/Benchmark](https://github.com/prozolic/CsToml/tree/main/sandbox/Benchmark).

### How to reproduce

```bash
cd sandbox/Benchmark
dotnet run -c Release --framework net10.0 -- --filter "*DefaultParseBenchmark*"
dotnet run -c Release --framework net10.0 -- --filter "*ClassDeserializationBenchmark*"
dotnet run -c Release --framework net10.0 -- --filter "*ClassSerializationBenchmark*"
dotnet run -c Release --framework net10.0 -- --filter "*KeyLookupBenchmark*"
```

### Parse TOML

[Parse benchmark](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ParseBenchmark.cs) (`DefaultParseBenchmark`) parses four TOML files into a TOML object.  
It compares CsToml (v1.9.0) with [Tommy](https://github.com/dezhidki/Tommy) (v3.1.2), [Tomlet](https://github.com/SamboyCoding/Tomlet) (v7.0.0), [Tomlyn](https://github.com/xoofx/Tomlyn) (v2.11.6) and [RStein.TOML](https://www.nuget.org/packages/RStein.TOML) (v1.1.0). `CsToml_Parse_FromUTF16` first converts the string to UTF-8 with `Encoding.UTF8.GetBytes`. `CsToml_Parse_FromUTF8` parses UTF-8 bytes directly.

* [config.toml](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Toml/config.toml): a config file modeled on common real-world files (`Cargo.toml`, `pyproject.toml` and application settings).
* [test.toml](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Toml/test.toml): examples of each TOML value type, tables and arrays of tables.
* [typical.toml](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Toml/typical.toml): a Cargo manifest modeled on real Rust projects.
* [worstcase.toml](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Toml/worstcase.toml): valid TOML made to miss the fast paths of the CsToml parser, such as many dotted keys and deep table headers.

#### config.toml

| Method                 | Runtime   | Mean      | Allocated  |
|----------------------- |---------- |----------:|-----------:|
| CsToml_Parse_FromUTF16 | .NET 10.0 |  17.05 us |   45.27 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 |  16.59 us |   39.46 KB |
| Tommy_Parse            | .NET 10.0 |  51.08 us |  144.84 KB |
| Tomlet_Parse           | .NET 10.0 |  78.97 us |  302.24 KB |
| Tomlyn_Parse           | .NET 10.0 | 117.05 us |   44.72 KB |
| RStein_Parse           | .NET 10.0 |  68.95 us |   78.69 KB |
|                        |           |           |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 |  17.36 us |   45.27 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 |  16.87 us |   39.46 KB |
| Tommy_Parse            | .NET 11.0 |  52.17 us |  144.55 KB |
| Tomlet_Parse           | .NET 11.0 |  76.88 us |  302.24 KB |
| Tomlyn_Parse           | .NET 11.0 | 102.91 us |   44.72 KB |
| RStein_Parse           | .NET 11.0 |  67.20 us |   78.69 KB |

#### test.toml

| Method                 | Runtime   | Mean      | Allocated  |
|----------------------- |---------- |----------:|-----------:|
| CsToml_Parse_FromUTF16 | .NET 10.0 |  12.07 us |   24.38 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 |  11.19 us |   20.97 KB |
| Tommy_Parse            | .NET 10.0 |  49.10 us |   93.81 KB |
| Tomlet_Parse           | .NET 10.0 |  55.62 us |  184.84 KB |
| Tomlyn_Parse           | .NET 10.0 | 102.67 us |      30 KB |
| RStein_Parse           | .NET 10.0 |  48.47 us |   46.55 KB |
|                        |           |           |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 |  11.90 us |   24.38 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 |  11.15 us |   20.97 KB |
| Tommy_Parse            | .NET 11.0 |  49.38 us |   93.28 KB |
| Tomlet_Parse           | .NET 11.0 |  54.84 us |  184.84 KB |
| Tomlyn_Parse           | .NET 11.0 |  94.05 us |      30 KB |
| RStein_Parse           | .NET 11.0 |  47.26 us |   46.54 KB |

#### typical.toml

| Method                 | Runtime   | Mean      | Allocated  |
|----------------------- |---------- |----------:|-----------:|
| CsToml_Parse_FromUTF16 | .NET 10.0 |  74.96 us |  202.46 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 |  72.73 us |  177.05 KB |
| Tommy_Parse            | .NET 10.0 | 202.14 us |  560.52 KB |
| Tomlet_Parse           | .NET 10.0 | 364.36 us | 1198.71 KB |
| Tomlyn_Parse           | .NET 10.0 | 467.42 us |  185.25 KB |
| RStein_Parse           | .NET 10.0 | 282.83 us |  341.46 KB |
|                        |           |           |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 |  76.11 us |  202.46 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 |  71.91 us |  177.05 KB |
| Tommy_Parse            | .NET 11.0 | 197.93 us |  560.19 KB |
| Tomlet_Parse           | .NET 11.0 | 363.14 us | 1198.71 KB |
| Tomlyn_Parse           | .NET 11.0 | 401.27 us |  185.25 KB |
| RStein_Parse           | .NET 11.0 | 281.87 us |  341.46 KB |

#### worstcase.toml

| Method                 | Runtime   | Mean      | Allocated  |
|----------------------- |---------- |----------:|-----------:|
| CsToml_Parse_FromUTF16 | .NET 10.0 |  84.86 us |  215.03 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 |  82.73 us |  204.61 KB |
| Tommy_Parse            | .NET 10.0 | 237.96 us |  651.92 KB |
| Tomlet_Parse           | .NET 10.0 | 377.28 us | 1222.04 KB |
| Tomlyn_Parse           | .NET 10.0 | 544.85 us |  225.05 KB |
| RStein_Parse           | .NET 10.0 | 303.33 us |  407.88 KB |
|                        |           |           |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 |  81.87 us |  215.03 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 |  79.42 us |  204.61 KB |
| Tommy_Parse            | .NET 11.0 | 231.54 us |  647.33 KB |
| Tomlet_Parse           | .NET 11.0 | 360.07 us | 1222.04 KB |
| Tomlyn_Parse           | .NET 11.0 | 473.38 us |  225.05 KB |
| RStein_Parse           | .NET 11.0 | 297.74 us |   407.8 KB |

### Deserialize / Serialize

[Deserialize/Serialize benchmark](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ClassDeserializationBenchmark.cs) and [Serialize](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/ClassSerializationBenchmark.cs) (`ClassDeserializationBenchmark` / `ClassSerializationBenchmark`) convert `TestTomlSerializedObject` to a string and back. This custom class has 9 values, including a table and an array of tables.  
It compares CsToml (v1.9.0) with Tomlet (v7.0.0) and Tomlyn (v2.11.6), with and without its source generator. The CsToml results include converting the string to UTF-8 (`Encoding.UTF8.GetBytes`) when deserializing, and converting UTF-8 back to a `string` when serializing. `CsToml_Serialize` writes to an `ArrayBufferWriter<byte>`, and `CsToml_Serialize2` uses the overload that returns a `ByteMemoryResult`.  

#### Deserialize

| Method                             | Runtime   | Mean      | Allocated |
|----------------------------------- |---------- |----------:|----------:|
| CsToml_Deserialize                 | .NET 10.0 |  1.827 us |   3.86 KB |
| Tomlet_Deserialize                 | .NET 10.0 | 28.536 us |   24.7 KB |
| Tomlyn_Deserialize                 | .NET 10.0 | 73.513 us |  32.25 KB |
| Tomlyn_Deserialize_SourceGenerator | .NET 10.0 |  9.800 us |   6.61 KB |
|                                    |           |           |           |
| CsToml_Deserialize                 | .NET 11.0 |  1.769 us |   3.86 KB |
| Tomlet_Deserialize                 | .NET 11.0 | 27.740 us |   24.7 KB |
| Tomlyn_Deserialize                 | .NET 11.0 | 72.966 us |  32.08 KB |
| Tomlyn_Deserialize_SourceGenerator | .NET 11.0 |  8.824 us |   6.61 KB |

#### Serialize

| Method                           | Runtime   | Mean        | Allocated |
|--------------------------------- |---------- |------------:|----------:|
| CsToml_Serialize                 | .NET 10.0 |    956.4 ns |    1632 B |
| CsToml_Serialize2                | .NET 10.0 |    925.3 ns |     840 B |
| Tomlet_Serialize                 | .NET 10.0 | 33,175.6 ns |   15017 B |
| Tomlyn_Serialize                 | .NET 10.0 | 60,897.8 ns |   29354 B |
| Tomlyn_Serialize_SourceGenerator | .NET 10.0 |  1,650.2 ns |    3744 B |
|                                  |           |             |           |
| CsToml_Serialize                 | .NET 11.0 |    944.8 ns |    1632 B |
| CsToml_Serialize2                | .NET 11.0 |    888.8 ns |     808 B |
| Tomlet_Serialize                 | .NET 11.0 | 32,795.0 ns |   15809 B |
| Tomlyn_Serialize                 | .NET 11.0 | 62,849.2 ns |   29170 B |
| Tomlyn_Serialize_SourceGenerator | .NET 11.0 |  1,606.6 ns |    3744 B |

### Key lookup

[Key lookup benchmark](https://github.com/prozolic/CsToml/blob/main/sandbox/Benchmark/Benchmark/KeyLookupBenchmark.cs) (`KeyLookupBenchmark`) looks up keys 1,000 times in a parsed TOML object (50 tables with 20 keys each).  
It compares CsToml (v1.9.0) with Tommy (v3.1.2), Tomlet (v7.0.0), Tomlyn (v2.11.6) and RStein.TOML (v1.1.0).

* `Hit` methods look up existing keys and read their values.
* `Miss` methods look up missing keys.
* `CsToml_Hit` and `CsToml_Miss` pass the key as a `string`. The results include converting the key to UTF-8.
* `CsToml_Hit_Utf8` and `CsToml_Miss_Utf8` pass the key as UTF-8 bytes.
* `RStein_Hit_TomlKey` and `RStein_Miss_TomlKey` reuse `TomlKey` instances of RStein.TOML.

With `ReadOnlySpan<byte>` keys, CsToml looks up existing keys at about the same speed as Tomlyn, Tomlet and Tommy. Missing keys take 1.2 to 1.9 times as long.  
With `string` keys, CsToml takes 2 to more than 4 times as long as these libraries. This comes from the design of CsToml, which stores keys as UTF-8.

`TomlDocumentNode.this[ReadOnlySpan<char> key]` lets you look up a key with a `string`, but it converts the key from UTF-16 to UTF-8 on every lookup. For better performance, pass the key as `ReadOnlySpan<byte>`, for example `RootNode["key"u8]`.

#### Hit

| Method              | Runtime   | Mean      | Allocated |
|-------------------- |---------- |----------:|----------:|
| CsToml_Hit          | .NET 10.0 | 19.441 us |         - |
| CsToml_Hit_Utf8     | .NET 10.0 |  7.047 us |         - |
| Tomlyn_Hit          | .NET 10.0 |  8.506 us |         - |
| Tomlet_Hit          | .NET 10.0 |  8.386 us |         - |
| Tommy_Hit           | .NET 10.0 |  8.939 us |         - |
| RStein_Hit          | .NET 10.0 | 54.006 us |   43600 B |
| RStein_Hit_TomlKey  | .NET 10.0 | 18.495 us |         - |
|                     |           |           |           |
| CsToml_Hit          | .NET 11.0 | 19.279 us |         - |
| CsToml_Hit_Utf8     | .NET 11.0 |  7.702 us |         - |
| Tomlyn_Hit          | .NET 11.0 |  7.910 us |         - |
| Tomlet_Hit          | .NET 11.0 |  7.863 us |         - |
| Tommy_Hit           | .NET 11.0 |  7.901 us |         - |
| RStein_Hit          | .NET 11.0 | 51.686 us |   43600 B |
| RStein_Hit_TomlKey  | .NET 11.0 | 18.477 us |         - |

#### Miss

| Method              | Runtime   | Mean      | Allocated |
|-------------------- |---------- |----------:|----------:|
| CsToml_Miss         | .NET 10.0 | 21.128 us |         - |
| CsToml_Miss_Utf8    | .NET 10.0 |  6.620 us |         - |
| Tomlyn_Miss         | .NET 10.0 |  5.347 us |         - |
| Tomlet_Miss         | .NET 10.0 |  4.315 us |         - |
| Tommy_Miss          | .NET 10.0 |  4.592 us |         - |
| RStein_Miss         | .NET 10.0 | 48.303 us |   43600 B |
| RStein_Miss_TomlKey | .NET 10.0 |  7.839 us |         - |
|                     |           |           |           |
| CsToml_Miss         | .NET 11.0 | 21.377 us |         - |
| CsToml_Miss_Utf8    | .NET 11.0 |  6.968 us |         - |
| Tomlyn_Miss         | .NET 11.0 |  5.326 us |         - |
| Tomlet_Miss         | .NET 11.0 |  3.740 us |         - |
| Tommy_Miss          | .NET 11.0 |  3.735 us |         - |
| RStein_Miss         | .NET 11.0 | 44.923 us |   43600 B |
| RStein_Miss_TomlKey | .NET 11.0 |  7.964 us |         - |

<details>
<summary>Benchmark detail result</summary>

#### Parse

| Method                 | Runtime   | TomlFile       | Mean      | Error    | StdDev   | Median    | Ratio | Gen0     | Gen1    | Allocated  |
|----------------------- |---------- |--------------- |----------:|---------:|---------:|----------:|------:|---------:|--------:|-----------:|
| CsToml_Parse_FromUTF16 | .NET 10.0 | config.toml    |  17.05 us | 0.109 us | 0.145 us |  17.03 us |  1.00 |   5.5237 |  0.6409 |   45.27 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 | config.toml    |  16.59 us | 0.080 us | 0.120 us |  16.58 us |  0.97 |   4.8218 |  0.5798 |   39.46 KB |
| Tommy_Parse            | .NET 10.0 | config.toml    |  51.08 us | 0.099 us | 0.141 us |  51.05 us |  3.00 |  17.7002 |  2.7466 |  144.84 KB |
| Tomlet_Parse           | .NET 10.0 | config.toml    |  78.97 us | 0.282 us | 0.414 us |  79.03 us |  4.63 |  36.9873 |  5.4932 |  302.24 KB |
| Tomlyn_Parse           | .NET 10.0 | config.toml    | 117.05 us | 0.076 us | 0.109 us | 117.02 us |  6.87 |   5.3711 |  0.6104 |   44.72 KB |
| RStein_Parse           | .NET 10.0 | config.toml    |  68.95 us | 0.107 us | 0.153 us |  68.95 us |  4.04 |   9.5215 |  1.8311 |   78.69 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 | config.toml    |  17.36 us | 0.066 us | 0.096 us |  17.38 us |  1.00 |   5.5237 |  0.6409 |   45.27 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 | config.toml    |  16.87 us | 0.070 us | 0.098 us |  16.86 us |  0.97 |   4.8218 |  0.5798 |   39.46 KB |
| Tommy_Parse            | .NET 11.0 | config.toml    |  52.17 us | 0.253 us | 0.346 us |  52.22 us |  3.00 |  17.6392 |  2.8687 |  144.55 KB |
| Tomlet_Parse           | .NET 11.0 | config.toml    |  76.88 us | 0.121 us | 0.174 us |  76.89 us |  4.43 |  36.9873 |  6.4697 |  302.24 KB |
| Tomlyn_Parse           | .NET 11.0 | config.toml    | 102.91 us | 0.430 us | 0.617 us | 103.18 us |  5.93 |   5.3711 |  0.6104 |   44.72 KB |
| RStein_Parse           | .NET 11.0 | config.toml    |  67.20 us | 0.669 us | 0.959 us |  66.91 us |  3.87 |   9.5215 |  1.8311 |   78.69 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 10.0 | test.toml      |  12.07 us | 0.068 us | 0.102 us |  12.09 us |  1.00 |   2.9755 |  0.2136 |   24.38 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 | test.toml      |  11.19 us | 0.021 us | 0.029 us |  11.20 us |  0.93 |   2.5635 |  0.1678 |   20.97 KB |
| Tommy_Parse            | .NET 10.0 | test.toml      |  49.10 us | 0.239 us | 0.335 us |  48.96 us |  4.07 |  11.4746 |  0.9766 |   93.81 KB |
| Tomlet_Parse           | .NET 10.0 | test.toml      |  55.62 us | 0.125 us | 0.180 us |  55.64 us |  4.61 |  22.5830 |  2.0142 |  184.84 KB |
| Tomlyn_Parse           | .NET 10.0 | test.toml      | 102.67 us | 0.415 us | 0.621 us | 102.64 us |  8.50 |   3.6621 |  0.2441 |      30 KB |
| RStein_Parse           | .NET 10.0 | test.toml      |  48.47 us | 0.263 us | 0.378 us |  48.66 us |  4.01 |   5.6763 |  0.5493 |   46.55 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 | test.toml      |  11.90 us | 0.063 us | 0.091 us |  11.91 us |  1.00 |   2.9755 |  0.2136 |   24.38 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 | test.toml      |  11.15 us | 0.033 us | 0.045 us |  11.16 us |  0.94 |   2.5635 |  0.1678 |   20.97 KB |
| Tommy_Parse            | .NET 11.0 | test.toml      |  49.38 us | 0.126 us | 0.184 us |  49.41 us |  4.15 |  11.4136 |  0.9766 |   93.28 KB |
| Tomlet_Parse           | .NET 11.0 | test.toml      |  54.84 us | 0.361 us | 0.481 us |  54.90 us |  4.61 |  22.5830 |  2.0752 |  184.84 KB |
| Tomlyn_Parse           | .NET 11.0 | test.toml      |  94.05 us | 1.477 us | 2.166 us |  92.34 us |  7.91 |   3.6621 |  0.2441 |      30 KB |
| RStein_Parse           | .NET 11.0 | test.toml      |  47.26 us | 0.119 us | 0.174 us |  47.24 us |  3.97 |   5.6763 |  0.5493 |   46.54 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 10.0 | typical.toml   |  74.96 us | 0.301 us | 0.442 us |  74.90 us |  1.00 |  24.7803 |  8.1787 |  202.46 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 | typical.toml   |  72.73 us | 0.406 us | 0.594 us |  72.51 us |  0.97 |  21.6064 |  8.5449 |  177.05 KB |
| Tommy_Parse            | .NET 10.0 | typical.toml   | 202.14 us | 2.458 us | 3.602 us | 201.14 us |  2.70 |  68.6035 | 29.2969 |  560.52 KB |
| Tomlet_Parse           | .NET 10.0 | typical.toml   | 364.36 us | 0.885 us | 1.269 us | 364.10 us |  4.86 | 146.4844 | 67.8711 | 1198.71 KB |
| Tomlyn_Parse           | .NET 10.0 | typical.toml   | 467.42 us | 1.949 us | 2.795 us | 468.69 us |  6.24 |  22.4609 |  7.3242 |  185.25 KB |
| RStein_Parse           | .NET 10.0 | typical.toml   | 282.83 us | 1.907 us | 2.854 us | 283.24 us |  3.77 |  41.5039 | 13.6719 |  341.46 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 | typical.toml   |  76.11 us | 1.314 us | 1.967 us |  76.50 us |  1.00 |  24.7803 |  8.1787 |  202.46 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 | typical.toml   |  71.91 us | 0.357 us | 0.523 us |  71.70 us |  0.95 |  21.6064 |  8.5449 |  177.05 KB |
| Tommy_Parse            | .NET 11.0 | typical.toml   | 197.93 us | 0.649 us | 0.910 us | 197.79 us |  2.60 |  68.3594 | 28.5645 |  560.19 KB |
| Tomlet_Parse           | .NET 11.0 | typical.toml   | 363.14 us | 1.310 us | 1.836 us | 363.38 us |  4.77 | 146.4844 | 69.3359 | 1198.71 KB |
| Tomlyn_Parse           | .NET 11.0 | typical.toml   | 401.27 us | 1.523 us | 2.184 us | 401.65 us |  5.28 |  22.4609 |  7.8125 |  185.25 KB |
| RStein_Parse           | .NET 11.0 | typical.toml   | 281.87 us | 1.405 us | 2.103 us | 281.96 us |  3.71 |  41.5039 | 19.5313 |  341.46 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 10.0 | worstcase.toml |  84.86 us | 0.456 us | 0.683 us |  84.68 us |  1.00 |  26.2451 |  9.5215 |  215.03 KB |
| CsToml_Parse_FromUTF8  | .NET 10.0 | worstcase.toml |  82.73 us | 0.283 us | 0.406 us |  82.78 us |  0.98 |  25.0244 | 10.8643 |  204.61 KB |
| Tommy_Parse            | .NET 10.0 | worstcase.toml | 237.96 us | 0.571 us | 0.800 us | 237.81 us |  2.80 |  79.5898 |  1.9531 |  651.92 KB |
| Tomlet_Parse           | .NET 10.0 | worstcase.toml | 377.28 us | 1.953 us | 2.863 us | 376.77 us |  4.45 | 149.4141 | 50.7813 | 1222.04 KB |
| Tomlyn_Parse           | .NET 10.0 | worstcase.toml | 544.85 us | 2.468 us | 3.618 us | 544.88 us |  6.42 |  27.3438 | 10.7422 |  225.05 KB |
| RStein_Parse           | .NET 10.0 | worstcase.toml | 303.33 us | 2.883 us | 4.134 us | 303.50 us |  3.57 |  49.8047 |  7.3242 |  407.88 KB |
|                        |           |                |           |          |          |           |       |          |         |            |
| CsToml_Parse_FromUTF16 | .NET 11.0 | worstcase.toml |  81.87 us | 0.407 us | 0.557 us |  81.87 us |  1.00 |  26.2451 |  9.6436 |  215.03 KB |
| CsToml_Parse_FromUTF8  | .NET 11.0 | worstcase.toml |  79.42 us | 0.509 us | 0.730 us |  79.47 us |  0.97 |  25.0244 | 10.7422 |  204.61 KB |
| Tommy_Parse            | .NET 11.0 | worstcase.toml | 231.54 us | 0.538 us | 0.789 us | 231.55 us |  2.83 |  79.1016 |  2.4414 |  647.33 KB |
| Tomlet_Parse           | .NET 11.0 | worstcase.toml | 360.07 us | 1.630 us | 2.389 us | 359.39 us |  4.40 | 149.4141 |  2.9297 | 1222.04 KB |
| Tomlyn_Parse           | .NET 11.0 | worstcase.toml | 473.38 us | 0.706 us | 1.035 us | 473.53 us |  5.78 |  27.3438 | 11.2305 |  225.05 KB |
| RStein_Parse           | .NET 11.0 | worstcase.toml | 297.74 us | 1.520 us | 2.276 us | 297.57 us |  3.64 |  49.8047 |  6.3477 |   407.8 KB |

#### Deserialize

| Method                             | Runtime   | Mean      | Error     | StdDev    | Gen0   | Gen1   | Allocated |
|----------------------------------- |---------- |----------:|----------:|----------:|-------:|-------:|----------:|
| CsToml_Deserialize                 | .NET 10.0 |  1.827 us | 0.0060 us | 0.0090 us | 0.4711 | 0.0038 |   3.86 KB |
| Tomlet_Deserialize                 | .NET 10.0 | 28.536 us | 0.0983 us | 0.1472 us | 3.0212 | 0.0305 |   24.7 KB |
| Tomlyn_Deserialize                 | .NET 10.0 | 73.513 us | 0.6812 us | 0.9769 us | 3.9063 | 0.1221 |  32.25 KB |
| Tomlyn_Deserialize_SourceGenerator | .NET 10.0 |  9.800 us | 0.0432 us | 0.0646 us | 0.8087 | 0.0153 |   6.61 KB |
|                                    |           |           |           |           |        |        |           |
| CsToml_Deserialize                 | .NET 11.0 |  1.769 us | 0.0059 us | 0.0086 us | 0.4711 | 0.0019 |   3.86 KB |
| Tomlet_Deserialize                 | .NET 11.0 | 27.740 us | 0.0813 us | 0.1216 us | 3.0212 | 0.0305 |   24.7 KB |
| Tomlyn_Deserialize                 | .NET 11.0 | 72.966 us | 0.2441 us | 0.3578 us | 3.9063 | 0.1221 |  32.08 KB |
| Tomlyn_Deserialize_SourceGenerator | .NET 11.0 |  8.824 us | 0.0307 us | 0.0460 us | 0.8087 | 0.0153 |   6.61 KB |

#### Serialize

| Method                           | Runtime   | Mean        | Error     | StdDev    | Median      | Gen0   | Gen1   | Allocated |
|--------------------------------- |---------- |------------:|----------:|----------:|------------:|-------:|-------:|----------:|
| CsToml_Serialize                 | .NET 10.0 |    956.4 ns |   4.87 ns |   6.99 ns |    954.9 ns | 0.1945 |      - |    1632 B |
| CsToml_Serialize2                | .NET 10.0 |    925.3 ns |   3.35 ns |   4.90 ns |    924.7 ns | 0.1001 |      - |     840 B |
| Tomlet_Serialize                 | .NET 10.0 | 33,175.6 ns | 178.73 ns | 261.97 ns | 33,123.2 ns | 1.7700 |      - |   15017 B |
| Tomlyn_Serialize                 | .NET 10.0 | 60,897.8 ns | 435.12 ns | 595.60 ns | 60,599.0 ns | 3.4790 | 0.0610 |   29354 B |
| Tomlyn_Serialize_SourceGenerator | .NET 10.0 |  1,650.2 ns |   6.40 ns |   9.38 ns |  1,652.9 ns | 0.4463 | 0.0038 |    3744 B |
|                                  |           |             |           |           |             |        |        |           |
| CsToml_Serialize                 | .NET 11.0 |    944.8 ns |  16.61 ns |  24.34 ns |    928.3 ns | 0.1945 |      - |    1632 B |
| CsToml_Serialize2                | .NET 11.0 |    888.8 ns |   4.55 ns |   6.67 ns |    888.0 ns | 0.0963 |      - |     808 B |
| Tomlet_Serialize                 | .NET 11.0 | 32,795.0 ns | 230.98 ns | 345.73 ns | 32,687.4 ns | 1.8311 |      - |   15809 B |
| Tomlyn_Serialize                 | .NET 11.0 | 62,849.2 ns | 347.18 ns | 497.92 ns | 62,757.7 ns | 3.4180 |      - |   29170 B |
| Tomlyn_Serialize_SourceGenerator | .NET 11.0 |  1,606.6 ns |   5.44 ns |   8.15 ns |  1,605.9 ns | 0.4463 | 0.0038 |    3744 B |

#### Key lookup

| Method              | Runtime   | Mean      | Error     | StdDev    | Median    | Ratio | Gen0   | Allocated |
|-------------------- |---------- |----------:|----------:|----------:|----------:|------:|-------:|----------:|
| CsToml_Hit          | .NET 10.0 | 19.441 us | 0.1084 us | 0.1589 us | 19.403 us |  1.00 |      - |         - |
| CsToml_Hit_Utf8     | .NET 10.0 |  7.047 us | 0.0164 us | 0.0240 us |  7.046 us |  0.36 |      - |         - |
| Tomlyn_Hit          | .NET 10.0 |  8.506 us | 0.1300 us | 0.1945 us |  8.522 us |  0.44 |      - |         - |
| Tomlet_Hit          | .NET 10.0 |  8.386 us | 0.0905 us | 0.1269 us |  8.478 us |  0.43 |      - |         - |
| Tommy_Hit           | .NET 10.0 |  8.939 us | 0.1149 us | 0.1684 us |  8.889 us |  0.46 |      - |         - |
| RStein_Hit          | .NET 10.0 | 54.006 us | 0.5325 us | 0.7806 us | 53.894 us |  2.78 | 5.1880 |   43600 B |
| RStein_Hit_TomlKey  | .NET 10.0 | 18.495 us | 0.0857 us | 0.1256 us | 18.489 us |  0.95 |      - |         - |
|                     |           |           |           |           |           |       |        |           |
| CsToml_Hit          | .NET 11.0 | 19.279 us | 0.0872 us | 0.1278 us | 19.286 us |  1.00 |      - |         - |
| CsToml_Hit_Utf8     | .NET 11.0 |  7.702 us | 0.0565 us | 0.0828 us |  7.726 us |  0.40 |      - |         - |
| Tomlyn_Hit          | .NET 11.0 |  7.910 us | 0.0271 us | 0.0388 us |  7.904 us |  0.41 |      - |         - |
| Tomlet_Hit          | .NET 11.0 |  7.863 us | 0.1202 us | 0.1799 us |  7.883 us |  0.41 |      - |         - |
| Tommy_Hit           | .NET 11.0 |  7.901 us | 0.2085 us | 0.2991 us |  7.706 us |  0.41 |      - |         - |
| RStein_Hit          | .NET 11.0 | 51.686 us | 0.2339 us | 0.3429 us | 51.700 us |  2.68 | 5.1880 |   43600 B |
| RStein_Hit_TomlKey  | .NET 11.0 | 18.477 us | 0.1375 us | 0.1882 us | 18.457 us |  0.96 |      - |         - |
|                     |           |           |           |           |           |       |        |           |
| CsToml_Miss         | .NET 10.0 | 21.128 us | 0.0353 us | 0.0528 us | 21.124 us |  1.00 |      - |         - |
| CsToml_Miss_Utf8    | .NET 10.0 |  6.620 us | 0.0741 us | 0.1087 us |  6.590 us |  0.31 |      - |         - |
| Tomlyn_Miss         | .NET 10.0 |  5.347 us | 0.0154 us | 0.0225 us |  5.346 us |  0.25 |      - |         - |
| Tomlet_Miss         | .NET 10.0 |  4.315 us | 0.0271 us | 0.0405 us |  4.315 us |  0.20 |      - |         - |
| Tommy_Miss          | .NET 10.0 |  4.592 us | 0.0196 us | 0.0274 us |  4.592 us |  0.22 |      - |         - |
| RStein_Miss         | .NET 10.0 | 48.303 us | 0.3377 us | 0.4950 us | 48.322 us |  2.29 | 5.1880 |   43600 B |
| RStein_Miss_TomlKey | .NET 10.0 |  7.839 us | 0.0566 us | 0.0847 us |  7.847 us |  0.37 |      - |         - |
|                     |           |           |           |           |           |       |        |           |
| CsToml_Miss         | .NET 11.0 | 21.377 us | 0.3964 us | 0.5932 us | 21.388 us |  1.00 |      - |         - |
| CsToml_Miss_Utf8    | .NET 11.0 |  6.968 us | 0.2095 us | 0.3136 us |  6.972 us |  0.33 |      - |         - |
| Tomlyn_Miss         | .NET 11.0 |  5.326 us | 0.0320 us | 0.0459 us |  5.325 us |  0.25 |      - |         - |
| Tomlet_Miss         | .NET 11.0 |  3.740 us | 0.0285 us | 0.0417 us |  3.744 us |  0.18 |      - |         - |
| Tommy_Miss          | .NET 11.0 |  3.735 us | 0.0379 us | 0.0556 us |  3.723 us |  0.17 |      - |         - |
| RStein_Miss         | .NET 11.0 | 44.923 us | 0.1387 us | 0.1989 us | 44.901 us |  2.10 | 5.1880 |   43600 B |
| RStein_Miss_TomlKey | .NET 11.0 |  7.964 us | 0.0878 us | 0.1259 us |  7.978 us |  0.37 |      - |         - |

</details>

UnitTest
---

Please note that we are using the TOML files located in the tests/ directory of the [toml-test (MIT License)](https://github.com/toml-lang/toml-test/tree/master/tests) for some of our unit tests.
The location is [here](https://github.com/prozolic/CsToml/tree/main/tests/CsToml.Tests/toml-test).

License
---

MIT License. Some code is implemented based on [dotnet/runtime](https://github.com/dotnet/runtime). Please check the original license.

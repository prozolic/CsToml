using CsToml.Formatter.Resolver;
using CsToml.Generator.Other;
using Shouldly;
using Utf8StringInterpolation;

namespace CsToml.Generator.Tests;

public class TypeLinqInterfaceTest
{
    private TypeLinqInterface typeLinqInterface;

    public TypeLinqInterfaceTest()
    {
        var dict = new Dictionary<int, string>()
        {
            [1] = "1",
            [2] = "1",
            [3] = "3",
        };
        var dict2 = new Dictionary<int, TestStruct>()
        {
            [1] = new() { Value = 123, Str = "123" },
            [2] = new() { Value = 123, Str = "123" },
            [3] = new() { Value = 789, Str = "789" },
        };
        typeLinqInterface = new TypeLinqInterface()
        {
            Lookup = dict.ToLookup(p => p.Value),
            Lookup2 = dict2.ToLookup(p => p.Value.Str),
            Grouping = dict.GroupBy(p => p.Value).First(),
            Grouping2 = dict2.ToLookup(p => p.Value.Str).First(),
        };
    }

    [Test]
    public void Serialize()
    {
        using var bytes = CsTomlSerializer.Serialize(typeLinqInterface);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Lookup = [ {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}, {\"3\" = [ [ 3, \"3\" ] ]} ]");
        writer.AppendLine("Lookup2 = [ {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}, {\"789\" = [ [ 3, {Value = 789, Str = \"789\"} ] ]} ]");
        writer.AppendLine("Grouping = {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}");
        writer.AppendLine("Grouping2 = {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(typeLinqInterface, Option.Header);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Lookup = [ {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}, {\"3\" = [ [ 3, \"3\" ] ]} ]");
        writer.AppendLine("Lookup2 = [ {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}, {\"789\" = [ [ 3, {Value = 789, Str = \"789\"} ] ]} ]");
        writer.AppendLine("Grouping = {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}");
        writer.AppendLine("Grouping2 = {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(typeLinqInterface, Option.ArrayHeader);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Lookup = [ {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}, {\"3\" = [ [ 3, \"3\" ] ]} ]");
        writer.AppendLine("Lookup2 = [ {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}, {\"789\" = [ [ 3, {Value = 789, Str = \"789\"} ] ]} ]");
        writer.AppendLine("Grouping = {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}");
        writer.AppendLine("Grouping2 = {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(typeLinqInterface, Option.HeaderAndArrayHeader);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Lookup = [ {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}, {\"3\" = [ [ 3, \"3\" ] ]} ]");
        writer.AppendLine("Lookup2 = [ {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}, {\"789\" = [ [ 3, {Value = 789, Str = \"789\"} ] ]} ]");
        writer.AppendLine("Grouping = {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}");
        writer.AppendLine("Grouping2 = {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);

    }

    [Test]
    public void Deserialize()
    {
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Lookup = [ {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}, {\"3\" = [ [ 3, \"3\" ] ]} ]");
        writer.AppendLine("Lookup2 = [ {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}, {\"789\" = [ [ 3, {Value = 789, Str = \"789\"} ] ]} ]");
        writer.AppendLine("Grouping = {\"1\" = [ [ 1, \"1\" ], [ 2, \"1\" ] ]}");
        writer.AppendLine("Grouping2 = {\"123\" = [ [ 1, {Value = 123, Str = \"123\"} ], [ 2, {Value = 123, Str = \"123\"} ] ]}");
        writer.Flush();

        var dict = new Dictionary<int, string>()
        {
            [1] = "1",
            [2] = "1",
            [3] = "3",
        };
        var dict2 = new Dictionary<int, TestStruct>()
        {
            [1] = new() { Value = 123, Str = "123" },
            [2] = new() { Value = 123, Str = "123" },
            [3] = new() { Value = 789, Str = "789" },
        };

        var type = CsTomlSerializer.Deserialize<TypeLinqInterface>(buffer.WrittenSpan);
        type.Lookup.ShouldBe(dict.ToLookup(p => p.Value));
        type.Lookup2.ShouldBe(dict2.ToLookup(p => p.Value.Str));
        type.Grouping.ShouldBe(dict.GroupBy(p => p.Value).First());
        type.Grouping2.ShouldBe(dict2.ToLookup(p => p.Value.Str).First());
    }
}

public class TypeGroupingArrayOfTableTest
{
    private TypeGroupingArrayOfTable typeGrouping;

    public TypeGroupingArrayOfTableTest()
    {
        typeGrouping = new TypeGroupingArrayOfTable()
        {
            Grouping = new[] { 1, 2 }.GroupBy(_ => "k").First(),
            Groupings = [new[] { new TestStruct() { Value = 1, Str = "x" } }.GroupBy(_ => "k").First()],
            Last = new[] { new TestStruct() { Value = 2, Str = "y" } }.GroupBy(_ => "t").First(),
        };
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(typeGrouping, Option.ArrayHeader);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Grouping = {\"k\" = [ 1, 2 ]}");
        writer.AppendLine("Last = {\"t\" = [ {Value = 2, Str = \"y\"} ]}");
        writer.AppendLine("[[Groupings]]");
        writer.AppendLine("\"k\" = [ {Value = 1, Str = \"x\"} ]");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(typeGrouping, Option.HeaderAndArrayHeader);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Grouping = {\"k\" = [ 1, 2 ]}");
        writer.AppendLine("Last = {\"t\" = [ {Value = 2, Str = \"y\"} ]}");
        writer.AppendLine("[[Groupings]]");
        writer.AppendLine("\"k\" = [ {Value = 1, Str = \"x\"} ]");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeAtRoot()
    {
        TomlValueFormatterResolver.IsRegistered<TypeGroupingArrayOfTable>().ShouldBeTrue();
        using var bytes = CsTomlSerializer.Serialize(typeGrouping.Last);

        bytes.ByteSpan.ToArray().ShouldBe("\"t\" = [ {Value = 2, Str = \"y\"} ]"u8.ToArray());
    }
}

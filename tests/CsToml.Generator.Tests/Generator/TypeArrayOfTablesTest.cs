using Shouldly;
using System.Collections.Immutable;
using Utf8StringInterpolation;
using CsToml.Generator.Other;
using CsToml.Formatter.Resolver;

namespace CsToml.Generator.Tests;

public class TypeArrayOfTablesTest
{
    private TypeArrayOfTable type;

    public TypeArrayOfTablesTest()
    {
        type = new TypeArrayOfTable()
        {
            Header = new TypeTomlSerializedObjectList()
            {
                Table2 = [
                    new TypeTable2(){ Table3 = new TypeTable3() { Value = "[1] This is TypeTable3" } },
                    new TypeTable2(){ Table3 = new TypeTable3() { Value = "[2] This is TypeTable3" } },
                    new TypeTable2(){ Table3 = new TypeTable3() { Value = "[3] This is TypeTable3" } }
                ],
            }
        };
    }

    [Test]
    public void Serialize()
    {
        using var bytes = CsTomlSerializer.Serialize(type);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Header.Table2 = [ {Table3.Value = \"[1] This is TypeTable3\"}, {Table3.Value = \"[2] This is TypeTable3\"}, {Table3.Value = \"[3] This is TypeTable3\"} ]");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.Header);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[Header]");
        writer.AppendLine("Table2 = [ {Table3.Value = \"[1] This is TypeTable3\"}, {Table3.Value = \"[2] This is TypeTable3\"}, {Table3.Value = \"[3] This is TypeTable3\"} ]");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[[Header.Table2]]");
        writer.AppendLine("Table3.Value = \"[1] This is TypeTable3\"");
        writer.AppendLine();
        writer.AppendLine("[[Header.Table2]]");
        writer.AppendLine("Table3.Value = \"[2] This is TypeTable3\"");
        writer.AppendLine();
        writer.AppendLine("[[Header.Table2]]");
        writer.AppendLine("Table3.Value = \"[3] This is TypeTable3\"");
        writer.AppendLine();
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.HeaderAndArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[Header]");
        writer.AppendLine("Table2 = [ {Table3.Value = \"[1] This is TypeTable3\"}, {Table3.Value = \"[2] This is TypeTable3\"}, {Table3.Value = \"[3] This is TypeTable3\"} ]");
        writer.Flush();

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void Deserialize()
    {
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[1] This is TypeTable3\"");
            writer.AppendLine();
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[2] This is TypeTable3\"");
            writer.AppendLine();
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[3] This is TypeTable3\"");
            writer.Flush();

            var typeArrayOfTable = CsTomlSerializer.Deserialize<TypeArrayOfTable>(buffer.WrittenSpan);
            Validate(typeArrayOfTable);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[1] This is TypeTable3\"");
            writer.AppendLine();
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[2] This is TypeTable3\"");
            writer.AppendLine();
            writer.AppendLine("[[Header.Table2]]");
            writer.AppendLine("Table3.Value = \"[3] This is TypeTable3\"");
            writer.AppendLine();
            writer.Flush();

            var typeArrayOfTable = CsTomlSerializer.Deserialize<TypeArrayOfTable>(buffer.WrittenSpan);
            Validate(typeArrayOfTable);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Header.Table2 = [ {Table3.Value = \"[1] This is TypeTable3\"}, {Table3.Value = \"[2] This is TypeTable3\"}, {Table3.Value = \"[3] This is TypeTable3\"} ]");
            writer.Flush();

            var typeArrayOfTable = CsTomlSerializer.Deserialize<TypeArrayOfTable>(buffer.WrittenSpan);
            Validate(typeArrayOfTable);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("[Header]");
            writer.AppendLine("Table2 = [ {Table3.Value = \"[1] This is TypeTable3\"}, {Table3.Value = \"[2] This is TypeTable3\"}, {Table3.Value = \"[3] This is TypeTable3\"} ]");
            writer.Flush();

            var typeArrayOfTable = CsTomlSerializer.Deserialize<TypeArrayOfTable>(buffer.WrittenSpan);
            Validate(typeArrayOfTable);
        }

        static void Validate(TypeArrayOfTable typeArrayOfTable)
        {
            typeArrayOfTable.ShouldNotBeNull();
            typeArrayOfTable.Header.Table2.Count.ShouldBe(3);
            typeArrayOfTable.Header.Table2[0].Table3.Value.ShouldBe("[1] This is TypeTable3");
            typeArrayOfTable.Header.Table2[1].Table3.Value.ShouldBe("[2] This is TypeTable3");
            typeArrayOfTable.Header.Table2[2].Table3.Value.ShouldBe("[3] This is TypeTable3");
        }
    }
}

public class TypeArrayOfTables2Test
{
    private TypeArrayOfTable2 type;

    public TypeArrayOfTables2Test()
    {
        type = new TypeArrayOfTable2()
        {
            Dict = new Dictionary<long, string>()
            {
                [123] = "Value",
                [-1] = "Value",
                [123456789] = "Value",
            },
            TestStructArray = new List<TestStruct?>()
            {
                 new TestStruct() { Value = 1234, Str = "Test1234" },
                 new TestStruct() { Value = 5678, Str = "Test5678" },
            }.ToImmutableArray(),
        };
    }

    [Test]
    public void Serialize()
    {
        using var bytes = CsTomlSerializer.Serialize(type);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("TestStructArray = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
        writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.Header);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("TestStructArray = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
        writer.AppendLine("[Dict]");
        writer.AppendLine("123 = \"Value\"");
        writer.AppendLine("-1 = \"Value\"");
        writer.AppendLine("123456789 = \"Value\"");
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Str = \"Test1234\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Str = \"Test5678\"");
        writer.AppendLine();
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.HeaderAndArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Str = \"Test1234\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Str = \"Test5678\"");
        writer.AppendLine();
        writer.AppendLine("[Dict]");
        writer.AppendLine("123 = \"Value\"");
        writer.AppendLine("-1 = \"Value\"");
        writer.AppendLine("123456789 = \"Value\"");
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void Deserialize()
    {
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("[Dict]");
            writer.AppendLine("123 = \"Value\"");
            writer.AppendLine("-1 = \"Value\"");
            writer.AppendLine("123456789 = \"Value\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Str = \"Test1234\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Str = \"Test5678\"");
            writer.Flush();

            var typeArrayOfTable2 = CsTomlSerializer.Deserialize<TypeArrayOfTable2>(buffer.WrittenSpan);
            Validate(typeArrayOfTable2);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("TestStructArray = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
            writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
            writer.Flush();

            var typeArrayOfTable2 = CsTomlSerializer.Deserialize<TypeArrayOfTable2>(buffer.WrittenSpan);
            Validate(typeArrayOfTable2);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("TestStructArray = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
            writer.AppendLine("[Dict]");
            writer.AppendLine("123 = \"Value\"");
            writer.AppendLine("-1 = \"Value\"");
            writer.AppendLine("123456789 = \"Value\"");
            writer.Flush();

            var typeArrayOfTable2 = CsTomlSerializer.Deserialize<TypeArrayOfTable2>(buffer.WrittenSpan);
            Validate(typeArrayOfTable2);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Str = \"Test1234\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Str = \"Test5678\"");
            writer.AppendLine();
            writer.Flush();

            var typeArrayOfTable2 = CsTomlSerializer.Deserialize<TypeArrayOfTable2>(buffer.WrittenSpan);
            Validate(typeArrayOfTable2);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Str = \"Test1234\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Str = \"Test5678\"");
            writer.AppendLine();
            writer.AppendLine("[Dict]");
            writer.AppendLine("123 = \"Value\"");
            writer.AppendLine("-1 = \"Value\"");
            writer.AppendLine("123456789 = \"Value\"");
            writer.Flush();

            var typeArrayOfTable2 = CsTomlSerializer.Deserialize<TypeArrayOfTable2>(buffer.WrittenSpan);
            Validate(typeArrayOfTable2);
        }

        static void Validate(TypeArrayOfTable2 typeArrayOfTable2)
        {
            typeArrayOfTable2.ShouldNotBeNull();
            typeArrayOfTable2.Dict.ShouldNotBeNull();
            typeArrayOfTable2.Dict[123].ShouldBe("Value");
            typeArrayOfTable2.Dict[-1].ShouldBe("Value");
            typeArrayOfTable2.Dict[123456789].ShouldBe("Value");
            typeArrayOfTable2.TestStructArray.Length.ShouldBe(2);
            typeArrayOfTable2.TestStructArray[0]!.Value.Str.ShouldBe("Test1234");
            typeArrayOfTable2.TestStructArray[0]!.Value.Value.ShouldBe(1234);
            typeArrayOfTable2.TestStructArray[1]!.Value.Str.ShouldBe("Test5678");
            typeArrayOfTable2.TestStructArray[1]!.Value.Value.ShouldBe(5678);
        }
    }
}

public class TypeArrayOfTables3Test
{
    private TypeArrayOfTable3 type;

    public TypeArrayOfTables3Test()
    {
        type = new TypeArrayOfTable3()
        {
            Name = "TestTypeArrayOfTable3",
            Dict = new Dictionary<long, string>()
            {
                [123] = "Value",
                [-1] = "Value",
                [123456789] = "Value",
            },
            TestStructArray = new List<TestStruct2?>()
            {
                new TestStruct2() { Value = 1234, Strs = ["Test1234", "Test5678"] },
                new TestStruct2() { Value = 5678, Strs = ["Test1357", "Test2468"], Simple = new Simple(){Value = "SIMPLE" } },
                new TestStruct2() { Value = 90, Strs = [] },
            }.ToImmutableArray(),
            TestStructs = [
                new TestStruct() { Value = 1234, Str = "Test1234" },
                new TestStruct() { Value = 5678, Str = "Test5678" },
            ]
        };
    }

    [Test]
    public void Serialize()
    {
        using var bytes = CsTomlSerializer.Serialize(type);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
        writer.AppendLine("TestStructs = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
        writer.AppendLine("TestStructArray = [ {Value = 1234, Strs = [ \"Test1234\", \"Test5678\" ]}, {Value = 5678, Strs = [ \"Test1357\", \"Test2468\" ], Simple = {Value = \"SIMPLE\"}}, {Value = 90, Strs = [ ]} ]");
        writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
        writer.Flush();

        var _ = CsTomlSerializer.Deserialize<TypeArrayOfTable3>(bytes.ByteSpan);

        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.Header);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
        writer.AppendLine("TestStructs = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
        writer.AppendLine("TestStructArray = [ {Value = 1234, Strs = [ \"Test1234\", \"Test5678\" ]}, {Value = 5678, Strs = [ \"Test1357\", \"Test2468\" ], Simple = {Value = \"SIMPLE\"}}, {Value = 90, Strs = [ ]} ]");
        writer.AppendLine("[Dict]");
        writer.AppendLine("123 = \"Value\"");
        writer.AppendLine("-1 = \"Value\"");
        writer.AppendLine("123456789 = \"Value\"");
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
        writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
        writer.AppendLine("[[TestStructs]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Str = \"Test1234\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructs]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Str = \"Test5678\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Strs = [ \"Test1234\", \"Test5678\" ]");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Strs = [ \"Test1357\", \"Test2468\" ]");
        writer.AppendLine("Simple = {Value = \"SIMPLE\"}");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 90");
        writer.AppendLine("Strs = [ ]");
        writer.AppendLine();
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.HeaderAndArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
        writer.AppendLine("[[TestStructs]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Str = \"Test1234\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructs]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Str = \"Test5678\"");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 1234");
        writer.AppendLine("Strs = [ \"Test1234\", \"Test5678\" ]");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 5678");
        writer.AppendLine("Strs = [ \"Test1357\", \"Test2468\" ]");
        writer.AppendLine("Simple = {Value = \"SIMPLE\"}");
        writer.AppendLine();
        writer.AppendLine("[[TestStructArray]]");
        writer.AppendLine("Value = 90");
        writer.AppendLine("Strs = [ ]");
        writer.AppendLine();
        writer.AppendLine("[Dict]");
        writer.AppendLine("123 = \"Value\"");
        writer.AppendLine("-1 = \"Value\"");
        writer.AppendLine("123456789 = \"Value\"");
        writer.Flush();
        var expected = buffer.ToArray();
        bytes.ByteSpan.ToArray().ShouldBe(expected);
    }

    [Test]
    public void Deserialize()
    {
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
            writer.AppendLine("TestStructs = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
            writer.AppendLine("TestStructArray = [ {Value = 1234, Strs = [ \"Test1234\", \"Test5678\" ]}, {Value = 5678, Strs = [ \"Test1357\", \"Test2468\" ], Simple = {Value = \"SIMPLE\"}}, {Value = 90, Strs = [ ]} ]");
            writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
            writer.Flush();

            var typeArrayOfTable3 = CsTomlSerializer.Deserialize<TypeArrayOfTable3>(buffer.WrittenSpan);
            Validate(typeArrayOfTable3);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
            writer.AppendLine("TestStructs = [ {Value = 1234, Str = \"Test1234\"}, {Value = 5678, Str = \"Test5678\"} ]");
            writer.AppendLine("TestStructArray = [ {Value = 1234, Strs = [ \"Test1234\", \"Test5678\" ]}, {Value = 5678, Strs = [ \"Test1357\", \"Test2468\" ], Simple = {Value = \"SIMPLE\"}}, {Value = 90, Strs = [ ]} ]");
            writer.AppendLine("[Dict]");
            writer.AppendLine("123 = \"Value\"");
            writer.AppendLine("-1 = \"Value\"");
            writer.AppendLine("123456789 = \"Value\"");
            writer.Flush();

            var typeArrayOfTable3 = CsTomlSerializer.Deserialize<TypeArrayOfTable3>(buffer.WrittenSpan);
            Validate(typeArrayOfTable3);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
            writer.AppendLine("Dict = {123 = \"Value\", -1 = \"Value\", 123456789 = \"Value\"}");
            writer.AppendLine("[[TestStructs]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Str = \"Test1234\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructs]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Str = \"Test5678\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Strs = [ \"Test1234\", \"Test5678\" ]");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Strs = [ \"Test1357\", \"Test2468\" ]");
            writer.AppendLine("Simple = {Value = \"SIMPLE\"}");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 90");
            writer.AppendLine("Strs = [ ]");
            writer.AppendLine();
            writer.Flush();

            var typeArrayOfTable3 = CsTomlSerializer.Deserialize<TypeArrayOfTable3>(buffer.WrittenSpan);
            Validate(typeArrayOfTable3);
        }
        {
            using var buffer = Utf8String.CreateWriter(out var writer);
            writer.AppendLine("Name = \"TestTypeArrayOfTable3\"");
            writer.AppendLine("[[TestStructs]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Str = \"Test1234\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructs]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Str = \"Test5678\"");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 1234");
            writer.AppendLine("Strs = [ \"Test1234\", \"Test5678\" ]");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 5678");
            writer.AppendLine("Strs = [ \"Test1357\", \"Test2468\" ]");
            writer.AppendLine("Simple = {Value = \"SIMPLE\"}");
            writer.AppendLine();
            writer.AppendLine("[[TestStructArray]]");
            writer.AppendLine("Value = 90");
            writer.AppendLine("Strs = [ ]");
            writer.AppendLine();
            writer.AppendLine("[Dict]");
            writer.AppendLine("123 = \"Value\"");
            writer.AppendLine("-1 = \"Value\"");
            writer.AppendLine("123456789 = \"Value\"");
            writer.Flush();

            var typeArrayOfTable3 = CsTomlSerializer.Deserialize<TypeArrayOfTable3>(buffer.WrittenSpan);
            Validate(typeArrayOfTable3);
        }

        static void Validate(TypeArrayOfTable3 typeArrayOfTable3)
        {
            typeArrayOfTable3.ShouldNotBeNull();
            typeArrayOfTable3.Dict.ShouldNotBeNull();
            typeArrayOfTable3.Dict[123].ShouldBe("Value");
            typeArrayOfTable3.Dict[-1].ShouldBe("Value");
            typeArrayOfTable3.Dict[123456789].ShouldBe("Value");
            typeArrayOfTable3.TestStructArray.Length.ShouldBe(3);

            typeArrayOfTable3.TestStructArray[0]!.Value.Value.ShouldBe(1234);
            typeArrayOfTable3.TestStructArray[0]!.Value.Strs.Length.ShouldBe(2);
            typeArrayOfTable3.TestStructArray[0]!.Value.Strs.SequenceEqual(["Test1234", "Test5678"]).ShouldBeTrue();
            typeArrayOfTable3.TestStructArray[0]!.Value.Simple.ShouldBeNull();

            typeArrayOfTable3.TestStructArray[1]!.Value.Value.ShouldBe(5678);
            typeArrayOfTable3.TestStructArray[1]!.Value.Strs.Length.ShouldBe(2);
            typeArrayOfTable3.TestStructArray[1]!.Value.Strs.SequenceEqual(["Test1357", "Test2468"]).ShouldBeTrue();
            typeArrayOfTable3.TestStructArray[1]!.Value.Simple.ShouldNotBeNull();
            typeArrayOfTable3.TestStructArray[1]!.Value.Simple!.Value.ShouldBe("SIMPLE");

            typeArrayOfTable3.TestStructArray[2]!.Value.Value.ShouldBe(90);
            typeArrayOfTable3.TestStructArray[2]!.Value.Strs.Length.ShouldBe(0);
            typeArrayOfTable3.TestStructArray[2]!.Value.Simple.ShouldBeNull();

            typeArrayOfTable3.TestStructs.ShouldNotBeNull();
            typeArrayOfTable3.TestStructs.Length.ShouldBe(2);
            typeArrayOfTable3.TestStructs[0].Str.ShouldBe("Test1234");
            typeArrayOfTable3.TestStructs[0].Value.ShouldBe(1234);
            typeArrayOfTable3.TestStructs[1].Str.ShouldBe("Test5678");
            typeArrayOfTable3.TestStructs[1].Value.ShouldBe(5678);
        }
    }
}

public class TypeDictionaryArrayOfTableTest
{
    [Test]
    public void SerializeObjectValueWithArrayHeaderOption()
    {
        var type = new TypeObjectValueArrayOfTable()
        {
            Items = [new TypeObjectValue() { Value = new Dictionary<string, object>() { ["a"] = 1, ["b"] = 2 }, Number = 3 }]
        };

        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[[Items]]");
        writer.AppendLine("Number = 3");
        writer.AppendLine("Value = {a = 1, b = 2}");
        writer.AppendLine();
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());

        var deserialized = CsTomlSerializer.Deserialize<TypeObjectValueArrayOfTable>(bytes.ByteSpan);
        deserialized.Items[0].Number.ShouldBe(3);
    }

    [Test]
    public void SerializeObjectDictionaryWithArrayHeaderOption()
    {
        var type = new TypeObjectDictionaryArrayOfTable()
        {
            Name = "Maps",
            Maps = [
                new Dictionary<string, TestStruct>()
                {
                    ["a"] = new TestStruct() { Value = 1, Str = "x" },
                    ["b"] = new TestStruct() { Value = 2, Str = "y" },
                },
            ]
        };

        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Name = \"Maps\"");
        writer.AppendLine("[[Maps]]");
        writer.AppendLine("a = {Value = 1, Str = \"x\"}");
        writer.AppendLine("b = {Value = 2, Str = \"y\"}");
        writer.AppendLine();
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());

        var deserialized = CsTomlSerializer.Deserialize<TypeObjectDictionaryArrayOfTable>(bytes.ByteSpan);
        deserialized.Name.ShouldBe("Maps");
        deserialized.Maps.Count.ShouldBe(1);
        deserialized.Maps[0].ShouldBe(type.Maps[0]);
    }

    [Test]
    public void SerializeObjectDictionaryAtRoot()
    {
        TomlValueFormatterResolver.IsRegistered<TypeObjectDictionaryArrayOfTable>().ShouldBeTrue();
        var map = new Dictionary<string, TestStruct>() { ["a"] = new TestStruct() { Value = 1, Str = "x" } };
        using var bytes = CsTomlSerializer.Serialize(map);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("a = {Value = 1, Str = \"x\"}");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeHashtableWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(CreateHashtableType(), Option.ArrayHeader);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Map = {m = {x = 2 }}");
        writer.AppendLine("[[Tables]]");
        writer.AppendLine("a = 1");
        writer.AppendLine();
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeHashtableWithHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(CreateHashtableType(), Option.Header);

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Tables = [ {a = 1 } ]");
        writer.AppendLine("[Map]");
        writer.AppendLine("[Map.m]");
        writer.AppendLine("x = 2");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    private static TypeHashtableArrayOfTable CreateHashtableType() => new()
    {
        Tables = [new System.Collections.Hashtable() { ["a"] = 1 }],
        Map = new() { ["m"] = new System.Collections.Hashtable() { ["x"] = 2 } },
    };
}

public class TypeNonTableElementArrayOfTableTest
{
    [Test]
    public void SerializeTableArrayBeforeNonTableArray()
    {
        TomlValueFormatterResolver.Register(new SpecialHashFormatter());
        var type = new TypeTableArrayBeforeNonTableArray()
        {
            Items = [new TestStruct() { Value = 1, Str = "x" }],
            Lists = [[2]],
            Arrays = [[4]],
            ArrayLists = [new System.Collections.ArrayList() { 5 }],
            Hashes = [new SpecialHash(6u)],
        };

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Arrays = [ [ 4 ] ]");
        writer.AppendLine("Hashes = [ 6 ]");
        writer.AppendLine("Lists = [ [ 2 ] ]");
        writer.AppendLine("ArrayLists = [ [ 5 ] ]");
        writer.AppendLine("[[Items]]");
        writer.AppendLine("Value = 1");
        writer.AppendLine("Str = \"x\"");
        writer.AppendLine();
        writer.Flush();

        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());

        using var headerBytes = CsTomlSerializer.Serialize(type, Option.HeaderAndArrayHeader);
        headerBytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    [SkipOnNativeAot("Known gap: the generated Register() does not register the ValueTuple<TElement, TPriority> that PriorityQueueFormatter uses.")]
    public void SerializePriorityQueueElementsWithArrayHeaderOption()
    {
        var type = new TypePriorityQueueArray()
        {
            Queues = [new PriorityQueue<string, int>([("q", 3)])],
        };

        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Queues = [ [ [ \"q\", 3 ] ] ]");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeObjectElementsWithArrayHeaderOption()
    {
        var type = new TypeObjectElementArray()
        {
            Tables = [new Dictionary<string, object>() { ["y"] = 6 }],
        };

        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Tables = [ {y = 6} ]");
        writer.Flush();

        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }
}

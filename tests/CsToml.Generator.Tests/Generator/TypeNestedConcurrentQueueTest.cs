using CsToml.Generator.Other;
using Shouldly;
using Utf8StringInterpolation;

namespace CsToml.Generator.Tests;

public class TypeNestedConcurrentQueueTest
{
    private readonly TypeNestedConcurrentQueueParent type = new()
    {
        Child = new() { Queue = new([new() { Value = "a" }, new() { Value = "b" }]) },
        Map = new() { ["x"] = new() { Queue = new([new() { Value = "c" }]) } },
    };

    [Test]
    public void SerializeRootWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type.Child, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[[Queue]]");
        writer.AppendLine("Value = \"a\"");
        writer.AppendLine();
        writer.AppendLine("[[Queue]]");
        writer.AppendLine("Value = \"b\"");
        writer.AppendLine();
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeWithArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.ArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("Map = {x = {Queue = [ {Value = \"c\"} ]}}");
        writer.AppendLine("Child = {Queue = [ {Value = \"a\"}, {Value = \"b\"} ]}");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }

    [Test]
    public void SerializeWithHeaderAndArrayHeaderOption()
    {
        using var bytes = CsTomlSerializer.Serialize(type, Option.HeaderAndArrayHeader);
        using var buffer = Utf8String.CreateWriter(out var writer);
        writer.AppendLine("[Map]");
        writer.AppendLine("x = {Queue = [ {Value = \"c\"} ]}");
        writer.AppendLine("[Child]");
        writer.AppendLine("Queue = [ {Value = \"a\"}, {Value = \"b\"} ]");
        writer.Flush();

        bytes.ByteSpan.ToArray().ShouldBe(buffer.ToArray());
    }
}

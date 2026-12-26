using BenchmarkDotNet.Attributes;
using Benchmark.Model;
using CsToml;
using System.Text;
using Tomlet;
using Tomlyn;

namespace Benchmark;

public class ClassDeserializationBenchmark
{
#pragma warning disable CS8618
    private static string tomlUtf16Text;
#pragma warning restore CS8618

    internal const string TomlText = @"
#Benchmark

Str = ""I'm a string. You can quote me. Name\tJos\u00E9\nLocation\tSF.""
Long = 456789
Float = 3.1415
Boolean = true

LocalDateTime = 1979-05-27T07:32:00
OffsetDateTime = 1979-05-27T07:32:00Z

Array = [ ""red"", ""yellow"", ""green"" ]

[Table]
Value = ""some string""

[[ArrayOfTable]]
Value =  ""Hammer""

[[ArrayOfTable]]
Value =  ""Hammer2""

[[ArrayOfTable]]
Value =  ""Hammer3""

";

    [GlobalSetup]
    public void GlobalSetup()
    {
        TomletMapper.Register();
        tomlUtf16Text = TomlText;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TestTomlSerializedObject CsToml_Deserialize()
    {
        var obj = CsTomlSerializer.Deserialize<TestTomlSerializedObject>(Encoding.UTF8.GetBytes(tomlUtf16Text)); //CsToml
        return obj;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TestTomlSerializedObject Tomlet_Deserialize()
    {
        var obj = TomletMain.To<TestTomlSerializedObject>(tomlUtf16Text); // Tomlet
        return obj;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TestTomlSerializedObject Tomlyn_Deserialize()
    {
        var obj = TomlSerializer.Deserialize<TestTomlSerializedObject>(tomlUtf16Text)!; // Tomlyn (reflection)
        return obj;
    }

    [BenchmarkCategory("Benchmark"), Benchmark]
    public TestTomlSerializedObject Tomlyn_Deserialize_SourceGenerator()
    {
        var obj = TomlSerializer.Deserialize(tomlUtf16Text, TomlynContext.Default.TestTomlSerializedObject)!; // Tomlyn (source generator)
        return obj;
    }
}


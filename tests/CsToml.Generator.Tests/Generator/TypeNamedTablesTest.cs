using CsToml.Error;
using CsToml.Generator.Other;
using Shouldly;
using System.Text;

namespace CsToml.Generator.Tests;

public class TypeNamedTablesTest
{
    [Test]
    [Arguments("[Tables.x]\nValue = 1\n[Tables.y]\nValue = 2\n[Tables.y.B]\nName = \"b\"\n")]
    [Arguments("Tables.x.Value = 1\nTables.y.Value = 2\nTables.y.B.Name = \"b\"\n")]
    public void Deserialize(string toml)
    {
        var type = CsTomlSerializer.Deserialize<TypeNamedTables>(Encoding.UTF8.GetBytes(toml));

        type.Tables.Count.ShouldBe(2);
        type.Tables["x"].Value.ShouldBe(1);
        type.Tables["y"].Value.ShouldBe(2);
        type.Tables["y"].B!.Name.ShouldBe("b");
    }

    [Test]
    public void NestedDictionary_RoundTripsInHeaderStyle()
    {
        var type = new TypeNamedTables()
        {
            Tables = [],
            Nested = new() { ["x"] = new() { ["a"] = 1, ["b"] = 2 }, ["empty"] = [] },
        };

        using var bytes = CsTomlSerializer.Serialize(type, Option.Header);
        var toml = Encoding.UTF8.GetString(bytes.ByteSpan);
        toml.ShouldContain("[Nested.x]");
        toml.ShouldContain("[Nested.empty]");

        var nested = CsTomlSerializer.Deserialize<TypeNamedTables>(bytes.ByteSpan).Nested;

        nested.Count.ShouldBe(2);
        nested["x"].ShouldBe(type.Nested["x"]);
        nested["empty"].ShouldBeEmpty();
    }

    [Test]
    public void TableForScalarValue_Throws()
    {
        var exception = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TypeNamedTables>("[Nested.x.a]\nb = 1\n"u8));

        exception.InnerException!.Message.ShouldBe("Cannot deserialize a TOML Table value to System.Int64.");
    }
}

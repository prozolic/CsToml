using CsToml.Error;

namespace CsToml.Tests;

public class ParseExceptionTest
{
    [Test]
    public void Message_ContainsLineNumberAndInnerException()
    {
        var parseException = Should.Throw<CsTomlSerializeException>(() => CsTomlSerializer.Deserialize<TomlDocument>("a = 1\n=\n"u8))
            .ParseExceptions!.ShouldHaveSingleItem();

        parseException.Message.ShouldBe(
            $"A syntax error (CsTomlException) was thrown while parsing line 2.{Environment.NewLine}{parseException.InnerException}");
    }
}

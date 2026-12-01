using Shouldly;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that the schema reaches standard output exactly as the schema provider wrote it, whatever the console width.
/// </summary>
public sealed class SchemaRawOutputTests
{
    [Fact]
    public void Schema_AtANarrowConsoleWidth_IsWrittenWithoutWrapping()
    {
        var host = CliTestHost.WithSubstitutes();
        host.Console.Width(20);
        string longSchema = "{ \"description\": \"" + new string('d', 400) + "\" }\n";
        host.UseCases.Schema.Returns(longSchema);

        host.Run("schema");

        host.RawOutput.Text.ShouldBe(longSchema);
    }
}

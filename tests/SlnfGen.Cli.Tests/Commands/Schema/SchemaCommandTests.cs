using Shouldly;
using SlnfGen.Cli.Tests.Support;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Schema;

/// <summary>
/// Checks that the schema command writes the schema text as it is, with nothing added by the console.
/// </summary>
public sealed class SchemaCommandTests
{
    [Fact]
    public void Schema_WritesTheSchemaTextToTheRawOutputUnchanged()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("schema");

        result.ExitCode.ShouldBe(0);
        host.RawOutput.Text.ShouldBe("{ \"type\": \"object\" }\n");
    }

    [Fact]
    public void Schema_DoesNotWriteToTheConsole()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("schema");

        result.Output.ShouldBeEmpty();
    }
}

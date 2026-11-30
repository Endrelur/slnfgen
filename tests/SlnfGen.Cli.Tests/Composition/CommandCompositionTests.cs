using Shouldly;
using SlnfGen.Cli.Tests.Support;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that every command resolves from the validated container of the composition root. The registration rule over the
/// whole container is checked in the architecture tests.
/// </summary>
public sealed class CommandCompositionTests
{
    [Theory]
    [InlineData("generate")]
    [InlineData("doctor")]
    [InlineData("init")]
    [InlineData("schema")]
    public void EveryCommand_ResolvesFromTheValidatedContainer(string commandName)
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run(commandName);

        result.ExitCode.ShouldBe(0);
    }
}

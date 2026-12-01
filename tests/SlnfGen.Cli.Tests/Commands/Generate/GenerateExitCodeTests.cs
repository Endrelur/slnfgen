using Shouldly;
using SlnfGen.Cli.Tests.Support;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Generate;

/// <summary>
/// Checks that every generate outcome maps to the exit code in the specification, through the real command.
/// </summary>
public sealed class GenerateExitCodeTests
{
    [Theory]
    [InlineData("clean", "generate", 0)]
    [InlineData("drift", "generate", 0)]
    [InlineData("drift", "generate --check", 1)]
    [InlineData("clean", "generate --check", 0)]
    [InlineData("error finding", "generate", 4)]
    [InlineData("error finding and drift", "generate --check", 4)]
    [InlineData("config not found", "generate", 2)]
    [InlineData("config invalid", "generate --check", 2)]
    [InlineData("solution not found", "generate", 4)]
    [InlineData("project unreadable", "generate", 4)]
    [InlineData("output write failed", "generate", 5)]
    [InlineData("unexpected", "generate", 70)]
    public void Generate_ExitsWithTheCodeOfItsOutcome(string scenario, string commandLine, int expectedExitCode)
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Returns(GenerationScenarios.For(scenario));

        CliRunResult result = host.Run(commandLine.Split(' '));

        result.ExitCode.ShouldBe(expectedExitCode);
    }
}

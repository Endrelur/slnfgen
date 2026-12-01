using Shouldly;
using SlnfGen.Cli.Host;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Tests.Support;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Host;

/// <summary>
/// Checks the animation policy as a table: every rule of the specification flips the answer on its own.
/// </summary>
public sealed class ConsoleCapabilitiesTests
{
    [Theory]
    [InlineData(true, true, false, false, false, null, null, true)]
    [InlineData(false, true, false, false, false, null, null, false)]
    [InlineData(true, false, false, false, false, null, null, false)]
    [InlineData(true, true, true, false, false, null, null, false)]
    [InlineData(true, true, false, true, false, null, null, false)]
    [InlineData(true, true, false, false, true, null, null, false)]
    [InlineData(true, true, false, false, false, "true", null, false)]
    [InlineData(true, true, false, false, false, "", null, true)]
    [InlineData(true, true, false, false, false, null, "1", false)]
    [InlineData(true, true, false, false, false, null, "", true)]
    [InlineData(true, true, false, false, false, "false", null, false)]
    public void AllowsAnimation_FollowsTheSpecificationRule(
        bool interactive,
        bool ansi,
        bool noAnimationFlag,
        bool jsonOutput,
        bool quiet,
        string? ciValue,
        string? noColorValue,
        bool expectedAllowed)
    {
        using TestConsole console = new();
        if (interactive)
        {
            console.Interactive();
        }

        console.SupportsAnsi(ansi);

        FakeCliEnvironment environment = new();
        SetIfPresent(environment, "CI", ciValue);
        SetIfPresent(environment, "NO_COLOR", noColorValue);
        var capabilities = new ConsoleCapabilities(console, environment);

        capabilities
            .AllowsAnimation(new ProgressOptions(
                NoAnimationFlag: noAnimationFlag,
                JsonOutput: jsonOutput,
                Quiet: quiet,
                Verbose: false))
            .ShouldBe(expectedAllowed);
    }

    private static void SetIfPresent(FakeCliEnvironment environment, string name, string? value)
    {
        if (value is not null)
        {
            environment.SetVariable(name, value);
        }
    }
}

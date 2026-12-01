using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the command application answers help and version requests.
/// </summary>
public sealed class CommandAppFactoryTests
{
    [Fact]
    public void HelpNamesTheApplicationAndExitsWithZero()
    {
        CliRunResult result = CliTestHost.WithSubstitutes().Run("--help");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("slnfgen");
    }

    [Fact]
    public void VersionPrintsTheAssemblyVersion()
    {
        CliRunResult result = CliTestHost.WithSubstitutes().Run("--version");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain(ApplicationVersion.Text);
    }
}

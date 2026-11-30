using Shouldly;
using SlnfGen.Cli.Composition;
using Spectre.Console.Cli.Testing;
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
        var tester = new CommandAppTester();
        tester.Configure(CommandAppFactory.ConfigureApplication);

        CommandAppResult result = tester.Run("--help");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("slnfgen");
    }

    [Fact]
    public void VersionPrintsTheAssemblyVersion()
    {
        var tester = new CommandAppTester();
        tester.Configure(CommandAppFactory.ConfigureApplication);

        CommandAppResult result = tester.Run("--version");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("0.1.0");
    }
}

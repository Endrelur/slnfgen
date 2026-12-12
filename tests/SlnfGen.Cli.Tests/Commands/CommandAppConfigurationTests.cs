using Shouldly;
using SlnfGen.Cli.Commands.Doctor;
using SlnfGen.Cli.Commands.Generate;
using SlnfGen.Cli.Commands.Init;
using SlnfGen.Cli.Commands.Schema;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;

using System.ComponentModel;
using System.Reflection;
using Xunit;

namespace SlnfGen.Cli.Tests.Commands;

/// <summary>
/// Checks that the command application describes itself: every command has a description, the help and version answer,
/// and the examples that the help shows are valid.
/// </summary>
public sealed class CommandAppConfigurationTests
{
    public static TheoryData<Type> Commands => new()
    {
        typeof(GenerateCommand),
        typeof(DoctorCommand),
        typeof(InitCommand),
        typeof(SchemaCommand),
    };

    [Theory]
    [MemberData(nameof(Commands))]
    public void EveryCommand_HasADescription(Type commandType)
    {
        commandType.GetCustomAttribute<DescriptionAttribute>().ShouldNotBeNull(commandType.Name);
    }

    [Fact]
    public void Help_ListsEveryCommand()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("--help");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain("generate");
        result.Output.ShouldContain("doctor");
        result.Output.ShouldContain("init");
        result.Output.ShouldContain("schema");
    }

    [Theory]
    [InlineData("generate")]
    [InlineData("doctor")]
    [InlineData("init")]
    [InlineData("schema")]
    public void CommandHelp_ValidatesItsExamplesAndExitsWithZero(string command)
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run(command, "--help");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain(command);
    }

    [Fact]
    public void Version_PrintsTheVersion()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("--version");

        result.ExitCode.ShouldBe(0);
        result.Output.ShouldContain(ApplicationVersion.Text);
    }

    [Fact]
    public void UnknownCommand_FailsAndShowsTheHelp()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("frobnicate");

        ExitCodeAssertions.Fail(result);
        result.Output.ShouldContain("frobnicate");
    }
}

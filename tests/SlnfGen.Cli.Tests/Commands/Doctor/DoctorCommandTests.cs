using Shouldly;
using SlnfGen.Cli.Commands.Doctor;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Tests.Support;

using Xunit;

namespace SlnfGen.Cli.Tests.Commands.Doctor;

/// <summary>
/// Checks the doctor command's options and its exit codes, through the real command with a substituted use case.
/// </summary>
public sealed class DoctorCommandTests
{
    [Fact]
    public void Doctor_WithoutArguments_ChecksSlnfgenJsonInTheCurrentDirectory()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("doctor");

        host.UseCases.Doctor.ReceivedRequest().ConfigPath.ShouldBe("slnfgen.json");
    }

    [Fact]
    public void Doctor_WithAConfigArgument_ChecksThatPath()
    {
        var host = CliTestHost.WithSubstitutes();

        host.Run("doctor", "configs/backend.json");

        host.UseCases.Doctor.ReceivedRequest().ConfigPath.ShouldBe("configs/backend.json");
    }

    [Fact]
    public void Doctor_WithFormatJson_ParsesTheJsonFormat()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("doctor", "--format", "json");

        result.Settings.ShouldBeOfType<DoctorSettings>().Format.ShouldBe(OutputFormat.Json);
    }

    [Fact]
    public void Doctor_WithVerboseAndQuiet_FailsValidationBeforeTheUseCaseRuns()
    {
        var host = CliTestHost.WithSubstitutes();

        CliRunResult result = host.Run("doctor", "-v", "-q");

        ExitCodeAssertions.Fail(result);
        result.Output.ShouldContain("--verbose and --quiet cannot be used together");
        host.UseCases.Doctor.AssertNotCalled();
    }

    [Theory]
    [InlineData("healthy", 0)]
    [InlineData("warning only", 0)]
    [InlineData("error finding", 3)]
    [InlineData("config not found", 2)]
    [InlineData("solution not found", 4)]
    [InlineData("unexpected", 70)]
    public void Doctor_ExitsWithTheCodeOfItsOutcome(string scenario, int expectedExitCode)
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Doctor.Returns(DoctorScenarios.For(scenario));

        CliRunResult result = host.Run("doctor");

        result.ExitCode.ShouldBe(expectedExitCode);
    }
}

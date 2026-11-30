using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Init;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that init and doctor text keep a long path on one unbroken line when the output is not an interactive terminal.
/// </summary>
public sealed class UnwrappedOutputTests
{
    private static readonly string LongPath = "/work/" + new string('p', 300) + "/App.slnx";

    [Fact]
    public void LongPath_IsLongerThanAnyDefaultConsoleWidth()
    {
        LongPath.Length.ShouldBeGreaterThanOrEqualTo(300);
    }

    [Fact]
    public void Init_PrintsALongConfigPathOnOneLine()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Init.Returns(Result.Success(new InitResult(ConfigPath: LongPath, SolutionPath: "App.slnx")));

        CliRunResult result = host.Run("init");

        result.ExitCode.ShouldBe(ExitCodes.Success);
        OutputAssertions.ShouldHaveLineContaining(result.Output, LongPath);
    }

    [Fact]
    public void Doctor_KeepsALongPathInAFindingOnOneLine()
    {
        var host = CliTestHost.WithSubstitutes();
        var finding = new Finding(Id: "CFG010", Severity: Severity.Info, Message: $"Config '{LongPath}' loads with 2 filter(s).", Hint: null);
        host.UseCases.Doctor.Returns(Result.Success(new DoctorReport([finding])));

        CliRunResult result = host.Run("doctor");

        OutputAssertions.ShouldHaveLineContaining(result.Output, LongPath);
    }
}

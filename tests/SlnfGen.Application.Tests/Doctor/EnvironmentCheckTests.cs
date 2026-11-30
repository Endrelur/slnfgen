using NSubstitute;
using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class EnvironmentCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_HealthyMachine_ReportsRuntimeSdkAndTerminalAsInfo()
    {
        var check = new EnvironmentCheck(bench.Probes.Environment);

        IReadOnlyList<Finding> findings = check.Run(bench.LoadAppContext());

        findings.Count.ShouldBe(3);
        findings.ShouldAllBe(finding => finding.Id == "DOC001" && finding.Severity == Severity.Info);
        findings[0].Message.ShouldContain(".NET 10.0.0 runtime");
    }

    [Fact]
    public void Run_SdkMissing_ReportsWarningWithInstallHint()
    {
        bench.Probes.Environment.IsDotnetSdkAvailable().Returns(returnThis: false);
        var check = new EnvironmentCheck(bench.Probes.Environment);

        IReadOnlyList<Finding> findings = check.Run(bench.LoadAppContext());

        findings.ShouldContainFinding(Severity.Warning, "The dotnet SDK was not found.");
        findings.Single(finding => finding.Severity == Severity.Warning).ShouldHaveHintContaining("dot.net");
    }

    [Fact]
    public void Run_NotATerminal_ReportsThatAnimationsAreOff()
    {
        bench.Probes.Environment.IsInteractiveTerminal.Returns(returnThis: false);
        var check = new EnvironmentCheck(bench.Probes.Environment);

        IReadOnlyList<Finding> findings = check.Run(bench.LoadAppContext());

        findings.ShouldContainFinding(Severity.Info, "Output is not a terminal, so animations are off.");
    }
}

using NSubstitute;
using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor.Scenarios;

public sealed class DoctorHealthScenarioTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_HealthyConfigAndSolution_EveryFindingIsOkAndNoErrorIsReported()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldAllBe(finding => finding.Severity == Severity.Info);
        report.HasErrors.ShouldBeFalse();
    }

    [Fact]
    public void Run_SdkMissing_ReportsWarningAndStillSucceeds()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());
        bench.Probes.Environment.IsDotnetSdkAvailable().Returns(returnThis: false);

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldContainFinding(Severity.Warning, "The dotnet SDK was not found.");
        report.HasErrors.ShouldBeFalse();
    }

    [Fact]
    public void Run_OutputDirectoryNotWritable_ReportsErrorNamingDirectory()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());
        bench.Probes.FileSystem.CanWriteToDirectory(TestConfig.ConfigDirectory).Returns(returnThis: false);

        DoctorReport report = DoctorStandardChecks.Run(bench);

        report.Findings.ShouldBeFinding("DOC042", Severity.Error, TestConfig.ConfigDirectory);
        report.HasErrors.ShouldBeTrue();
    }
}

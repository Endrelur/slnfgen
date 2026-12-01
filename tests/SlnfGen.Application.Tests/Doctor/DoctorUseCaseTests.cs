using NSubstitute;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorUseCaseTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Execute_CancelledBeforeChecks_ReturnsCancelledFailureAndRunsNoCheck()
    {
        IDoctorCheck check = DoctorChecks.Reporting(new Finding("A001", Severity.Info, "Never."));
        bench.UseConfig(DoctorTestBench.AppFilter());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Result<DoctorReport> result = DoctorRuns.Attempt(bench, [check], cancellation.Token);

        ResultAssertions.ShouldBeCancelled(result);
        DoctorChecks.ShouldNotHaveRun(check);
    }

    [Fact]
    public void LoadContext_ConfigPathRequested_LoadsThatFile()
    {
        bench.UseConfig(DoctorTestBench.AppFilter());

        bench.LoadConfiguredContext();

        bench.Ports.ConfigLoader.Received(1).Load(TestConfig.ConfigPath);
    }
}

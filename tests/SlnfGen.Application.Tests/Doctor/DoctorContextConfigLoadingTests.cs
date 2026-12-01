using NSubstitute;
using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorContextConfigLoadingTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void LoadContext_ConfigCannotBeLoaded_KeepsFailureAndReadsNothing()
    {
        bench.FailConfig(ErrorCode.ConfigInvalid, "Unknown property.");

        DoctorContext context = bench.LoadConfiguredContext();

        ResultAssertions.ErrorOf(context.Config).Message.ShouldBe("Unknown property.");
        context.Solutions.ShouldBeEmpty();
        bench.Ports.SolutionReader.DidNotReceive().Read(Arg.Any<string>());
    }

    [Fact]
    public void LoadContext_CancelledBeforeStart_LoadsNoSolutions()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorContext context = bench.LoadContextCancelled();

        context.Solutions.ShouldBeEmpty();
        bench.Ports.SolutionReader.DidNotReceive().Read(Arg.Any<string>());
    }
}

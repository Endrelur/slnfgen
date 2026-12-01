using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class DoctorContextFilterLoadingTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void LoadContext_FilterUsesLoadedSolution_SelectsItsProjects()
    {
        bench.AddAppSolution();

        DoctorFilter filter = bench.LoadAppFilter();

        ResultAssertions.ValueOf(filter.Selection!).Projects.Count.ShouldBe(1);
    }

    [Fact]
    public void LoadContext_SolutionMissing_LeavesSelectionNull()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));

        DoctorFilter filter = bench.LoadAppFilter();

        filter.Selection.ShouldBeNull();
    }

    [Fact]
    public void LoadContext_FilterFileExists_ReadsItAsSolutionFilter()
    {
        bench.AddAppSolution();
        bench.Ports.Files.Store(GenerateScenario.DefaultOutput, GenerateScenario.AppAndLibFilter());

        DoctorFilter filter = bench.LoadAppFilter();

        ResultAssertions.ValueOf(filter.ExistingFilter).Projects.Count.ShouldBe(2);
        filter.OutputPath.ShouldBe(GenerateScenario.DefaultOutput);
    }

    [Fact]
    public void LoadContext_FilterFileMissing_ReportsNotFoundForExistingFilter()
    {
        bench.AddAppSolution();

        DoctorFilter filter = bench.LoadAppFilter();

        ResultAssertions.ErrorOf(filter.ExistingFilter).Code.ShouldBe(ErrorCode.FilterNotFound);
    }
}

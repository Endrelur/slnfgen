using NSubstitute;
using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

/// <summary>
/// Tests what loading the doctor context reads: the configuration, the solutions with their graphs and findings, the
/// filters that use each solution, and how one solution is shared between filters.
/// </summary>
public sealed class DoctorContextLoadingTests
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

    [Fact]
    public void LoadContext_TwoFiltersUseOneSolution_ReadsItOnce()
    {
        bench.AddAppSolution();

        bench.LoadContext(DoctorTestBench.AppFilter(), FilterSpecBuilder.Named("Lib").Include("Lib").Build());

        bench.Ports.SolutionReader.Received(1).Read(GenerateScenario.SolutionPath);
    }

    [Fact]
    public void LoadContext_TwoSolutions_LoadsEachAndAttachesItsFilters()
    {
        bench.AddAppSolution();
        const string otherSolution = "/repo/other/Other.slnx";
        bench.Ports.Solutions.Add(new SolutionFixture(otherSolution).WithProject("Other/Other.csproj"));

        DoctorContext context = bench.LoadContext(
            DoctorTestBench.AppFilter(),
            FilterSpecBuilder.Named("OtherOnly").ForSolution("../other/Other.slnx").Include("Other").Build());

        context.Solutions.Count.ShouldBe(2);
        context.Solutions[0].SolutionPath.ShouldBe(GenerateScenario.SolutionPath);
        context.Solutions[0].Filters.Single().Spec.Name.ShouldBe("App");
        context.Solutions[1].SolutionPath.ShouldBe(otherSolution);
        context.Solutions[1].Filters.Single().Spec.Name.ShouldBe("OtherOnly");
    }

    [Fact]
    public void LoadContext_SolutionLoads_KeepsModelAndGraphWithoutFindings()
    {
        bench.AddAppSolution();

        DoctorSolution solution = bench.LoadAppSolution();

        ResultAssertions.ValueOf(solution.Model).Projects.Count.ShouldBe(2);
        solution.Graph.ShouldNotBeNull();
        solution.Graph.Count.ShouldBe(2);
        solution.LoadFindings.ShouldBeEmpty();
    }

    [Fact]
    public void LoadContext_SolutionMissing_LeavesGraphNullAndAddsNoLoadFinding()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));

        DoctorSolution solution = bench.LoadAppSolution();

        ResultAssertions.ErrorOf(solution.Model).Code.ShouldBe(ErrorCode.SolutionNotFound);
        solution.Graph.ShouldBeNull();
        solution.LoadFindings.ShouldBeEmpty();
    }

    [Fact]
    public void LoadContext_ProjectCannotBeRead_KeepsGraphAndReportsProjectFinding()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, GenerateScenario.LibPath)
            .WithUnreadableProject(GenerateScenario.LibPath, "Broken XML."));

        DoctorSolution solution = bench.LoadAppSolution();

        solution.Graph.ShouldNotBeNull();
        solution.LoadFindings.ShouldBeFinding("GEN003", Severity.Error, GenerateScenario.LibPath, "Broken XML.");
    }

    [Fact]
    public void LoadContext_GraphCannotBeBuilt_ReportsAnErrorFindingAndNoGraph()
    {
        bench.AddAppSolution();
        bench.UseConfig(DoctorTestBench.AppFilter());

        DoctorSolution solution = bench.LoadContextCancelledDuringRead().Solutions.Single();

        solution.Graph.ShouldBeNull();
        solution.LoadFindings.ShouldBeFinding(GraphCheck.FindingId, Severity.Error, "could not be built");
    }
}

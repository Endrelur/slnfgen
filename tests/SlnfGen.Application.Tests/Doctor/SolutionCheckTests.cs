using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class SolutionCheckTests
{
    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_SolutionLoads_ReportsInfoWithProjectCount()
    {
        bench.AddAppSolution();

        new SolutionCheck().Run(bench.LoadAppContext())
            .ShouldBeFinding("DOC020", Severity.Info, GenerateScenario.SolutionPath, "2 project(s)");
    }

    [Fact]
    public void Run_SolutionMissing_ReportsOneErrorNamingItWithHint()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));

        IReadOnlyList<Finding> findings = new SolutionCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC020", Severity.Error, GenerateScenario.SolutionPath, "Missing.");
        findings.Single().ShouldHaveHintContaining("'solution' path");
    }

    [Fact]
    public void Run_NoSolutionsLoaded_ReportsNothing()
    {
        bench.FailConfig(ErrorCode.ConfigNotFound, "No configuration file.");

        new SolutionCheck().Run(bench.LoadConfiguredContext()).ShouldBeEmpty();
    }
}

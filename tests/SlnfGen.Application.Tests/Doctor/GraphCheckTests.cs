using Shouldly;
using SlnfGen.Application.Doctor;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Doctor;

public sealed class GraphCheckTests
{
    private const string SharedPath = "Shared/Shared.csproj";

    private readonly DoctorTestBench bench = new();

    [Fact]
    public void Run_HealthyGraph_ReportsInfo()
    {
        bench.AddAppSolution();

        IReadOnlyList<Finding> findings = new GraphCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC030", Severity.Info, GenerateScenario.SolutionPath);
    }

    [Fact]
    public void Run_ReferenceOutsideSolution_PassesGen001ThroughWithoutOkLine()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, "../" + SharedPath));

        IReadOnlyList<Finding> findings = new GraphCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("GEN001", Severity.Warning, GenerateScenario.AppPath, "../" + SharedPath);
        ResultAssertions.WithId(findings, "DOC030").ShouldBeEmpty();
    }

    [Fact]
    public void Run_ReferenceCycle_ReportsWarningNamingBothProjects()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, GenerateScenario.LibPath)
            .WithProject(GenerateScenario.LibPath, GenerateScenario.AppPath));

        IReadOnlyList<Finding> findings = new GraphCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC030", Severity.Warning, GenerateScenario.AppPath, GenerateScenario.LibPath);
    }

    [Fact]
    public void Run_DuplicateProjectNames_ReportsWarningNamingBothPaths()
    {
        bench.Ports.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject("App/Shared.csproj")
            .WithProject("Lib/Shared.csproj"));

        IReadOnlyList<Finding> findings = new GraphCheck().Run(bench.LoadAppContext());

        findings.ShouldBeFinding("DOC030", Severity.Warning, "App/Shared.csproj", "Lib/Shared.csproj", "'Shared'");
    }

    [Fact]
    public void Run_SolutionUnreadable_ReportsNothing()
    {
        bench.Ports.Solutions.Fail(GenerateScenario.SolutionPath, new Error(ErrorCode.SolutionNotFound, "Missing."));

        new GraphCheck().Run(bench.LoadAppContext()).ShouldBeEmpty();
    }
}

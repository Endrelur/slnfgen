using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersInputFindingTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_ReferenceOutsideSolution_ReportsWarningNamingSourceAndTarget()
    {
        bench.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithProject(GenerateScenario.AppPath, "../Shared/Shared.csproj"));
        GenerateScenario.UseAppFilterOnly(bench, withDependencies: false);

        GenerateRuns.Execute(bench).Findings.ShouldBeFinding(
            "GEN001",
            Severity.Warning,
            GenerateScenario.AppPath,
            "../Shared/Shared.csproj");
    }

    [Fact]
    public void Execute_UnresolvedReference_ReportsWarningAndStillWrites()
    {
        bench.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath).WithUnresolvedReference(
            path: GenerateScenario.AppPath,
            include: "$(Missing)/Lib.csproj",
            reason: "Property Missing is not defined.",
            kind: UnresolvedReferenceKind.UndefinedProperty));
        GenerateScenario.UseAppFilterOnly(bench, withDependencies: false);

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Findings.ShouldBeFinding("GEN002", Severity.Warning, "$(Missing)/Lib.csproj");
        GenerateRuns.WriteCount(bench).ShouldBe(1);
    }

    [Fact]
    public void Execute_UnreadableProject_ReportsErrorAndKeepsWritingFilters()
    {
        bench.Solutions.Add(new SolutionFixture(GenerateScenario.SolutionPath)
            .WithUnreadableProject("Broken/Broken.csproj", "Malformed XML.")
            .WithProject(GenerateScenario.AppPath));
        GenerateScenario.UseAppFilterOnly(bench, withDependencies: false);

        GenerationReport report = GenerateRuns.Execute(bench);

        report.Findings.ShouldBeFinding("GEN003", Severity.Error, "Broken/Broken.csproj", "Malformed XML.");
        GenerateRuns.WriteCount(bench).ShouldBe(1);
    }
}

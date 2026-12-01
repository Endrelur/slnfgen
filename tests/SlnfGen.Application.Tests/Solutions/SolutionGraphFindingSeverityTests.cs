using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks how the severity of an unresolved reference depends on its kind: an imported file that is not read is
/// information, and every other kind is a warning.
/// </summary>
public sealed class SolutionGraphFindingSeverityTests
{
    private const string SolutionPath = "/repo/src/App.slnx";
    private const string AppPath = "App/App.csproj";

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_ImportedFile_ReportsInformationOnly()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolvedReference(
            path: AppPath,
            include: "..\\Shared\\shared.props",
            reason: "imported file is not scanned for references",
            kind: UnresolvedReferenceKind.Import));

        Load().Findings.ShouldBeFinding(
            "GEN002",
            Severity.Info,
            AppPath,
            "..\\Shared\\shared.props",
            "imported file is not scanned for references");
    }

    [Theory]
    [InlineData(UnresolvedReferenceKind.UndefinedProperty)]
    [InlineData(UnresolvedReferenceKind.ItemTransform)]
    [InlineData(UnresolvedReferenceKind.Wildcard)]
    [InlineData(UnresolvedReferenceKind.UpdateOrRemove)]
    [InlineData(UnresolvedReferenceKind.MissingInclude)]
    public void Load_EveryKindExceptImport_ReportsWarning(UnresolvedReferenceKind kind)
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolvedReference(
            path: AppPath,
            include: "Lib.csproj",
            reason: "a reason",
            kind: kind));

        Load().Findings.ShouldBeFinding("GEN002", Severity.Warning, AppPath, "Lib.csproj", "a reason");
    }

    [Fact]
    public void Load_ConditionedReference_ReportsWarningThatSaysItIsKept()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolvedReference(
            path: AppPath,
            include: "Lib.csproj",
            reason: "has a Condition that is not evaluated",
            kind: UnresolvedReferenceKind.Condition));

        Load().Findings.ShouldBeFinding(
            "GEN002",
            Severity.Warning,
            AppPath,
            "Lib.csproj",
            "has a Condition that is not evaluated; the reference is kept.");
    }

    private SolutionGraphSet Load()
    {
        return ResultAssertions.ValueOf(SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath));
    }
}

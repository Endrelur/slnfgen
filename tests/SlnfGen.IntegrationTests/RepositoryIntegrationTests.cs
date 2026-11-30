using SlnfGen.IntegrationTests.Checks;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// The integration checks that the CLI must pass on one big repository. Each test delegates to a check class, so this class
/// lists the checks and nothing else. Each repository class supplies its name and, when a defect is open, a known-issue reason.
/// </summary>
public abstract class RepositoryIntegrationTests(string repositoryName)
{
    /// <summary>
    /// Gets the open defect that keeps the dependency-edge comparison with the oracle from passing, or null when it must pass.
    /// </summary>
    protected virtual string? KnownDependencyIssue => null;

    [Fact]
    public void Generate_ExitsWithZero_AndListsTheFiltersInOrder()
    {
        RunChecks.GenerateExitsWithZeroAndListsTheFilters(repositoryName);
    }

    [Fact]
    public void Everything_ListsEveryProjectOfTheSolutionOnce()
    {
        CountChecks.EverythingListsEveryProjectOnce(repositoryName);
    }

    [Fact]
    public void FilterCounts_MatchTheObservedNumbers()
    {
        CountChecks.FilterCountsMatchObserved(repositoryName);
    }

    [Fact]
    public void FindingCounts_MatchTheObservedNumbers()
    {
        CountChecks.FindingCountsMatchObserved(repositoryName);
    }

    [Fact]
    public void ProjectCounts_AgreeWithTheOracle()
    {
        CountChecks.ProjectCountsAgreeWithOracle(repositoryName);
    }

    [Fact]
    public void DependencyEdges_AgreeWithTheOracle()
    {
        CountChecks.DependencyEdgesAgreeWithOracle(repositoryName, KnownDependencyIssue);
    }

    [Fact]
    public void UnresolvedReferences_AreReportedByKind_AndAgreeWithTheOracle()
    {
        ReferenceChecks.UnresolvedReferencesAgreeWithOracle(repositoryName);
    }

    [Fact]
    public void ProjectFailuresAndCycles_AgreeWithTheOracle()
    {
        ReferenceChecks.ProjectFailuresAndCyclesAgreeWithOracle(repositoryName);
    }

    [Fact]
    public void ListedProjects_ExistOnDisk_AndBelongToTheSolution()
    {
        FilterListChecks.ListedProjectsExistAndBelongToTheSolution(repositoryName);
    }

    [Fact]
    public void ListedProjects_UseBackslashes_AndNameEachProjectOnce()
    {
        FilterListChecks.ListedProjectsUseBackslashesAndNameEachProjectOnce(repositoryName);
    }

    [Fact]
    public void GeneratedFilters_AreAcceptedByDotnetSln()
    {
        FilterExecutionChecks.FiltersAreAcceptedByDotnetSln(repositoryName);
    }

    [Fact]
    public void Parallel_WritesFilesByteIdenticalToTheDefault()
    {
        ParallelChecks.ParallelWritesFilesByteIdenticalToTheDefault(repositoryName);
    }

    [Fact]
    public void Check_ExitsZeroWhenCurrent_AndOneAfterAnEdit()
    {
        RunChecks.CheckExitsZeroWhenCurrentAndOneAfterAnEdit(repositoryName);
    }

    [Fact]
    public void Doctor_ExitsZeroOrThree_AndPrintsOneJsonDocument()
    {
        RunChecks.DoctorExitsWithZeroOrThreeAndPrintsOneJsonDocument(repositoryName);
    }
}

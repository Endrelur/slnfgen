using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Compares the number of projects and findings that one repository run produces with the observed numbers and the oracle.
/// </summary>
internal static class CountChecks
{
    /// <summary>
    /// Checks that the everything filter lists each project of the solution once, including projects with the same file name.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void EverythingListsEveryProjectOnce(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        var solution = SolutionProjects.Read(scenario.SolutionPath);

        report.ProjectCountOf("everything").ShouldBe(scenario.Pin.Expectations.Oracle.ProjectsInSolution);
        report.ProjectCountOf("everything").ShouldBe(solution.ListedCount);
    }

    /// <summary>
    /// Checks the number of projects in each filter against the numbers recorded for the pinned commit.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void FilterCountsMatchObserved(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        IReadOnlyDictionary<string, int> expected = scenario.Pin.Expectations.Observed.Filters;

        var actual = report.Filters.ToDictionary(
            filter => filter.Name,
            filter => filter.ProjectCount,
            StringComparer.Ordinal);
        actual.ShouldBe(new Dictionary<string, int>(expected, StringComparer.Ordinal));
    }

    /// <summary>
    /// Checks the number of findings of each identifier against the numbers recorded for the pinned commit.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void FindingCountsMatchObserved(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        IReadOnlyDictionary<string, int> expected = scenario.Pin.Expectations.Observed.Findings;

        var actual = expected.Keys.ToDictionary(id => id, report.CountFindings, StringComparer.Ordinal);
        actual.ShouldBe(new Dictionary<string, int>(expected, StringComparer.Ordinal));
    }

    /// <summary>
    /// Checks the project counts of the no-tests and one-without-dependencies filters against the oracle.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void ProjectCountsAgreeWithOracle(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        OracleNumbers oracle = scenario.Pin.Expectations.Oracle;

        report.ProjectCountOf("no-tests").ShouldBe(oracle.NoTests);
        report.ProjectCountOf("one-without-deps").ShouldBe(oracle.WithoutDependencies);
    }

    /// <summary>
    /// Checks the dependency closure, the references outside the solution and the references of excluded projects against the
    /// oracle. A known issue turns this check into a skip that names the issue.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    /// <param name="knownIssue">The open defect that keeps this comparison from passing, or null when it must pass.</param>
    public static void DependencyEdgesAgreeWithOracle(string repositoryName, string? knownIssue)
    {
        if (knownIssue is not null)
        {
            Assert.Skip(knownIssue);
        }

        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        OracleNumbers oracle = scenario.Pin.Expectations.Oracle;

        report.ProjectCountOf("one-with-deps").ShouldBe(oracle.WithDependencies);
        report.CountFindings("GEN001").ShouldBe(oracle.OutsideSolutionReferences);
        report.CountFindings("SEL002").ShouldBe(oracle.ExcludedReferencesFromKept);
    }
}

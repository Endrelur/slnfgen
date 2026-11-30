using Shouldly;
using SlnfGen.IntegrationTests.Support;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Compares the references that the tool reports as unresolved, and the project and cycle findings, with the oracle's counts
/// of the same kinds.
/// </summary>
internal static class ReferenceChecks
{
    /// <summary>
    /// Checks that every GEN002 finding belongs to a known kind, and that each kind is counted as the oracle counts it.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void UnresolvedReferencesAgreeWithOracle(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        OracleNumbers oracle = scenario.Pin.Expectations.Oracle;
        IReadOnlyDictionary<string, int> kinds = ReferenceCategory.CountUnresolvedReferences(report);

        kinds[ReferenceCategory.Unclassified].ShouldBe(0, "every GEN002 message must belong to a known kind");
        kinds[ReferenceCategory.Import].ShouldBe(oracle.ImportReferences);
        kinds[ReferenceCategory.Conditioned].ShouldBe(oracle.ConditionedReferences);
        kinds[ReferenceCategory.Wildcard].ShouldBe(oracle.WildcardReferences);
        kinds[ReferenceCategory.Transform].ShouldBe(oracle.TransformReferences);
        kinds[ReferenceCategory.UndefinedProperty].ShouldBe(oracle.UndefinedPropertyReferences);
        kinds[ReferenceCategory.UpdateOrRemove].ShouldBe(oracle.UpdateOrRemoveReferences);
        kinds[ReferenceCategory.MissingInclude].ShouldBe(oracle.MissingIncludeReferences);
    }

    /// <summary>
    /// Checks that unparseable projects and reference cycles are reported as the oracle counts them.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void ProjectFailuresAndCyclesAgreeWithOracle(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        OracleNumbers oracle = scenario.Pin.Expectations.Oracle;

        report.CountFindings("GEN003").ShouldBe(oracle.UnparseableProjects);
        report.CountFindings("SEL003").ShouldBe(oracle.Cycles);
    }
}

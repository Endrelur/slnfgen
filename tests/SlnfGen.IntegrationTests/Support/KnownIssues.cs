namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The reasons that a test skips while a known defect is open. Each skip names the defect, and is removed when the defect is fixed.
/// </summary>
internal static class KnownIssues
{
    /// <summary>
    /// A user property value keeps no trailing separator, so $(RepoRoot)src joins to a path outside the solution.
    /// </summary>
    public const string RepoRootTrailingSeparator =
        "Known issue: a configured property loses its trailing separator, so $(RepoRoot)src resolves outside "
        + "the solution. Remove this skip when the dependency closure matches the oracle on aspnetcore.";
}

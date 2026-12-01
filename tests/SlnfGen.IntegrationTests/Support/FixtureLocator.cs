using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Decides whether a fixture checkout can be used, and returns the path of its solution. A missing checkout skips the test
/// on a developer machine and fails it in CI, where the fetch step must have run.
/// </summary>
internal static class FixtureLocator
{
    private const string FixturesFolderVariable = "SLNFGEN_FIXTURES_DIR";
    private const string CiVariable = "CI";
    private const string GitHeadPath = ".git/HEAD";

    /// <summary>
    /// Gets the folder that holds the fixture checkouts. The environment variable replaces the default of .fixtures at the
    /// repository root.
    /// </summary>
    public static string FixturesFolder
    {
        get
        {
            string? configured = Environment.GetEnvironmentVariable(FixturesFolderVariable);
            return string.IsNullOrWhiteSpace(configured)
                ? RepositoryFiles.PathOf(".fixtures")
                : Path.GetFullPath(configured);
        }
    }

    /// <summary>
    /// Returns the full path of the solution of a fixture, after checking that the checkout exists and is at the pinned commit.
    /// </summary>
    /// <param name="name">The name of the fixture, such as sdk.</param>
    /// <param name="pin">The pin that the checkout must match.</param>
    /// <returns>The full path of the solution file.</returns>
    public static string RequireSolution(string name, FixturePin pin)
    {
        string checkoutFolder = Path.Combine(FixturesFolder, name);
        string solutionPath = Path.Combine(checkoutFolder, pin.Solution);
        if (!File.Exists(solutionPath))
        {
            FailOrSkipMissing(name, solutionPath);
        }

        RequirePinnedCommit(name, checkoutFolder, pin.Commit);
        return solutionPath;
    }

    private static void FailOrSkipMissing(string name, string solutionPath)
    {
        string message = $"The fixture '{name}' is missing: {solutionPath} does not exist. "
            + $"Run scripts/fetch-fixtures.sh {name}.";
        if (IsContinuousIntegration())
        {
            Assert.Fail(message);
        }

        Assert.Skip($"run scripts/fetch-fixtures.sh {name}");
    }

    private static void RequirePinnedCommit(string name, string checkoutFolder, string pinnedCommit)
    {
        string headPath = Path.Combine(checkoutFolder, GitHeadPath);
        string head = File.Exists(headPath) ? File.ReadAllText(headPath).Trim() : string.Empty;
        if (!string.Equals(head, pinnedCommit, StringComparison.Ordinal))
        {
            Assert.Fail(
                $"The fixture '{name}' is at '{head}', but fixtures.json pins {pinnedCommit}. "
                + $"Run scripts/fetch-fixtures.sh {name} to fetch the pinned commit.");
        }
    }

    private static bool IsContinuousIntegration()
    {
        return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(CiVariable));
    }
}

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One pinned fixture from fixtures.json: where it comes from, the solution to run against, and what the run must produce.
/// </summary>
/// <param name="Url">The repository the fixture is cloned from.</param>
/// <param name="Commit">The full commit SHA that the fixture is pinned to.</param>
/// <param name="Solution">The solution file, relative to the fixture root.</param>
/// <param name="CentralProject">The project whose dependency closure the closure filters start from.</param>
/// <param name="Properties">The property values the configuration sets, such as RepoRoot. Each is a path relative to the
/// solution folder, as the oracle reads it. The scenario writes it relative to the configuration file.</param>
/// <param name="Expectations">The numbers the run must produce, observed on the pinned commit and computed by the oracle.</param>
/// <param name="Performance">The single-thread baseline that the performance guard compares with, or null before one is
/// recorded.</param>
/// <param name="ParallelPerformance">The baseline of a run with four project reading workers, or null before one is
/// recorded.</param>
internal sealed record FixturePin(
    string Url,
    string Commit,
    string Solution,
    string CentralProject,
    IReadOnlyDictionary<string, string> Properties,
    FixtureExpectations Expectations,
    FixturePerformance? Performance = null,
    FixturePerformance? ParallelPerformance = null);

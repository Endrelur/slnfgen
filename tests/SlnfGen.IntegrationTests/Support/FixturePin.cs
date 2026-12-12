namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One pinned fixture from fixtures.json: where it comes from, the solution to run against, and what the run must produce.
/// Only the integration fixtures carry expectations and a central project. The statistics corpus entries carry neither, so
/// their accessors fail with the entry's name instead of returning null.
/// </summary>
/// <param name="Url">The repository the fixture is cloned from.</param>
/// <param name="Commit">The full commit SHA that the fixture is pinned to.</param>
/// <param name="Solution">The solution file, relative to the fixture root.</param>
/// <param name="CentralProject">The project whose dependency closure the closure filters start from, or null for a corpus-only entry.</param>
/// <param name="Properties">The property values the configuration sets, such as RepoRoot. Each is a path relative to the
/// solution folder, as the oracle reads it. The scenario writes it relative to the configuration file.</param>
/// <param name="Expectations">The numbers the run must produce, observed on the pinned commit and computed by the oracle, or
/// null for a corpus-only entry.</param>
/// <param name="Performance">The single-thread baseline that the performance guard compares with, or null before one is
/// recorded.</param>
/// <param name="ParallelPerformance">The baseline of a run with four project reading workers, or null before one is
/// recorded.</param>
/// <param name="Purposes">What the entry is for: integration, corpus and timing. Empty when the entry names none.</param>
/// <param name="Note">One line on why the entry is pinned, or null.</param>
/// <param name="Generate">Where the generated solution goes: checkout or cache, or null when the solution is not generated.</param>
internal sealed record FixturePin(
    string Url,
    string Commit,
    string Solution,
    string? CentralProject,
    IReadOnlyDictionary<string, string> Properties,
    FixtureExpectations? Expectations,
    FixturePerformance? Performance = null,
    FixturePerformance? ParallelPerformance = null,
    IReadOnlyList<string>? Purposes = null,
    string? Note = null,
    string? Generate = null)
{
    /// <summary>
    /// Gets the purposes of the entry, or an empty list when it names none.
    /// </summary>
    /// <returns>The purposes.</returns>
    public IReadOnlyList<string> PurposeList()
    {
        return Purposes ?? [];
    }

    /// <summary>
    /// Gets the expectations of the entry, or fails with a message that names the fixture when it has none.
    /// </summary>
    /// <param name="name">The name of the fixture, such as xunit.</param>
    /// <returns>The expectations.</returns>
    public FixtureExpectations RequireExpectations(string? name = null)
    {
        return Expectations ?? throw new InvalidOperationException(
            $"The fixture '{name ?? Url}' has no expectations in fixtures.json, so no integration check can run on it.");
    }

    /// <summary>
    /// Gets the central project of the entry, or fails with a message that names the fixture when it has none.
    /// </summary>
    /// <param name="name">The name of the fixture, such as xunit.</param>
    /// <returns>The name of the central project.</returns>
    public string RequireCentralProject(string? name = null)
    {
        return CentralProject ?? throw new InvalidOperationException(
            $"The fixture '{name ?? Url}' has no centralProject in fixtures.json, so no integration check can run on it.");
    }
}

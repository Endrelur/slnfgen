namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The numbers that the tool produced on a pinned commit, recorded in fixtures.json so that a change in behaviour shows up as a
/// failing test.
/// </summary>
/// <param name="Filters">The number of projects each filter lists, keyed by filter name.</param>
/// <param name="Findings">The number of findings of each identifier, keyed by identifier.</param>
internal sealed record ObservedNumbers(
    IReadOnlyDictionary<string, int> Filters,
    IReadOnlyDictionary<string, int> Findings);

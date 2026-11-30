using System.Text.Json.Serialization;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The JSON report of one generate run, as the tool writes it with --format json.
/// </summary>
/// <param name="Filters">One outcome per filter, in configuration order.</param>
/// <param name="Findings">The warnings and errors of the run.</param>
/// <param name="HasDrift">True when a filter differs from the file on disk or is missing.</param>
internal sealed record GenerateReport(
    IReadOnlyList<FilterOutcome> Filters,
    IReadOnlyList<FindingEntry> Findings,
    [property: JsonPropertyName("hasDrift")] bool HasDrift)
{
    /// <summary>
    /// Gets the number of projects that a filter lists.
    /// </summary>
    /// <param name="filterName">The name of the filter.</param>
    /// <returns>The project count of the filter.</returns>
    public int ProjectCountOf(string filterName)
    {
        return Filters.Single(filter => string.Equals(filter.Name, filterName, StringComparison.Ordinal)).ProjectCount;
    }

    /// <summary>
    /// Counts the findings with one identifier.
    /// </summary>
    /// <param name="id">The identifier, such as GEN002.</param>
    /// <returns>The number of findings with that identifier.</returns>
    public int CountFindings(string id)
    {
        return FindingsWithId(id).Count;
    }

    /// <summary>
    /// Lists the findings with one identifier.
    /// </summary>
    /// <param name="id">The identifier, such as GEN002.</param>
    /// <returns>The findings with that identifier, in report order.</returns>
    public IReadOnlyList<FindingEntry> FindingsWithId(string id)
    {
        return Findings.Where(finding => string.Equals(finding.Id, id, StringComparison.Ordinal)).ToList();
    }
}

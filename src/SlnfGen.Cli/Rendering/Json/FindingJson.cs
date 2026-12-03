using SlnfGen.Domain.Findings;
using System.Text.Json.Serialization;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// One finding as the JSON output shows it.
/// </summary>
/// <param name="Id">The stable identifier of the finding.</param>
/// <param name="Severity">The severity in lower case: info, warning or error.</param>
/// <param name="Message">What was found.</param>
/// <param name="Hint">The suggested fix, or null when there is none.</param>
/// <param name="Details">The items behind a summary message. The key is left out when there are none.</param>
/// <param name="Evidence">The facts behind the finding. Present, possibly empty, for the identifiers in <see cref="EvidenceIds"/>; left out otherwise.</param>
internal sealed record FindingJson(
    string Id,
    string Severity,
    string Message,
    string? Hint,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Details,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<EvidenceJson>? Evidence)
{
    /// <summary>
    /// The identifiers whose findings always carry an evidence array, so that a collector can read every one of them.
    /// </summary>
    private static readonly HashSet<string> EvidenceIds = new(StringComparer.Ordinal)
    {
        "GEN002", "GEN003", "GEN006", "GEN007", "GEN008", "GEN009", "GEN010",
    };

    /// <summary>
    /// Converts a finding to its JSON shape.
    /// </summary>
    /// <param name="finding">The finding to convert.</param>
    /// <returns>The JSON shape of the finding.</returns>
    public static FindingJson From(Finding finding)
    {
        return new FindingJson(
            Id: finding.Id,
            Severity: EnumNames.Lower(finding.Severity),
            Message: finding.Message,
            Hint: finding.Hint,
            Details: finding.Details,
            Evidence: EvidenceOf(finding));
    }

    private static IReadOnlyList<EvidenceJson>? EvidenceOf(Finding finding)
    {
        if (finding.Evidence is null)
        {
            return EvidenceIds.Contains(finding.Id) ? [] : null;
        }

        return [.. finding.Evidence.Select(EvidenceJson.From)];
    }
}

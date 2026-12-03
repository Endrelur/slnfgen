using SlnfGen.Domain.Findings;
using System.Text.Json;
using System.Text.Json.Nodes;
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
/// <param name="Evidence">The facts behind the finding, each an evidence element, and after them the truncation marker when some were left out. Present, possibly empty, for the identifiers in <see cref="EvidenceIds"/>; left out otherwise.</param>
internal sealed record FindingJson(
    string Id,
    string Severity,
    string Message,
    string? Hint,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? Details,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<JsonNode>? Evidence)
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

    private static List<JsonNode>? EvidenceOf(Finding finding)
    {
        if (finding.Evidence is null)
        {
            return EvidenceIds.Contains(finding.Id) ? [] : null;
        }

        List<JsonNode> elements = [.. finding.Evidence.Select(evidence => ElementOf(EvidenceJson.From(evidence)))];
        if (finding.EvidenceOmitted > 0)
        {
            // The marker is not a fact: a consumer that reads the elements by their kind skips it, and it says how many were cut.
            elements.Add(new JsonObject
            {
                ["kind"] = "truncated",
                ["omitted"] = finding.EvidenceOmitted,
            });
        }

        return elements;
    }

    private static JsonNode ElementOf(EvidenceJson evidence)
    {
        return JsonSerializer.SerializeToNode(evidence, CliJsonContext.Default.EvidenceJson)!;
    }
}

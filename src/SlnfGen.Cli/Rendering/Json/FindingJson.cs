using SlnfGen.Domain.Findings;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// One finding as the JSON output shows it.
/// </summary>
/// <param name="Id">The stable identifier of the finding.</param>
/// <param name="Severity">The severity in lower case: info, warning or error.</param>
/// <param name="Message">What was found.</param>
/// <param name="Hint">The suggested fix, or null when there is none.</param>
internal sealed record FindingJson(string Id, string Severity, string Message, string? Hint)
{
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
            Hint: finding.Hint);
    }
}

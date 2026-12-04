namespace SlnfGen.Domain.Findings;

/// <summary>
/// A problem or observation found while reading the configuration, the solution or the project files, reported to
/// the user with a stable identifier.
/// </summary>
/// <param name="Id">A stable identifier that tools and tests can match on.</param>
/// <param name="Severity">How serious the finding is.</param>
/// <param name="Message">What was found, in a sentence a person can act on.</param>
/// <param name="Hint">An optional suggestion for fixing the finding.</param>
/// <param name="Details">The items behind a summary message, shown in full at verbose output and in JSON.</param>
/// <param name="Evidence">The facts behind the finding, for the JSON output only, or null when the finding carries none.</param>
/// <param name="EvidenceOmitted">The number of facts that the output leaves out, after the element cap; zero when none were left out.</param>
public sealed record Finding(
    string Id,
    Severity Severity,
    string Message,
    string? Hint = null,
    IReadOnlyList<string>? Details = null,
    IReadOnlyList<FindingEvidence>? Evidence = null,
    int EvidenceOmitted = 0);

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The JSON report of one doctor run, as the tool writes it with --format json.
/// </summary>
/// <param name="Findings">The result of every check, in check order.</param>
/// <param name="HasErrors">True when any check found an error.</param>
internal sealed record DoctorReport(IReadOnlyList<FindingEntry> Findings, bool HasErrors);

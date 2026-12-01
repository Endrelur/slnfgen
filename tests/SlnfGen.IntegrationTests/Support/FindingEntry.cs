namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// One finding as the JSON report shows it. The identifier tells the kind of finding, and the message names the references.
/// </summary>
/// <param name="Id">The stable identifier, such as GEN002.</param>
/// <param name="Severity">The severity in lower case: info, warning or error.</param>
/// <param name="Message">What was found.</param>
/// <param name="Hint">The suggested fix, or null when there is none.</param>
internal sealed record FindingEntry(string Id, string Severity, string Message, string? Hint);

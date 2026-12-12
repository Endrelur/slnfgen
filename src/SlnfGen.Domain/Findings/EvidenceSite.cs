namespace SlnfGen.Domain.Findings;

/// <summary>
/// One place in a file, a site of a property that is read.
/// </summary>
/// <param name="File">The file, as the findings show it.</param>
/// <param name="Line">The line of the read, or 0 when it is not known.</param>
public sealed record EvidenceSite(string File, int Line);

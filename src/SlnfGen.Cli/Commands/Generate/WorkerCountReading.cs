namespace SlnfGen.Cli.Commands.Generate;

/// <summary>
/// The number that the parallel flag holds, and whether the text was a whole number at all.
/// </summary>
/// <param name="IsWholeNumber">True when the text is a whole number.</param>
/// <param name="Workers">The number, or zero when the text is not a whole number.</param>
internal sealed record WorkerCountReading(bool IsWholeNumber, int Workers);

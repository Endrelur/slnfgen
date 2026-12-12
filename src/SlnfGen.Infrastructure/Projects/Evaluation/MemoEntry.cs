namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One remembered evaluation: the input values, the outcome, and the undefined properties that the evaluation read, in order.
/// </summary>
/// <param name="Inputs">The values of the names that the expression can read, in the order of the slot's names.</param>
/// <param name="ExistsDirectory">The folder that Exists resolved against, or null when the expression has no Exists.</param>
/// <param name="Verdict">The verdict of a condition.</param>
/// <param name="Value">The value of a value expression.</param>
/// <param name="Undefined">The undefined properties that the evaluation read, in order.</param>
internal sealed record MemoEntry(
    ValueOutcome[] Inputs,
    string? ExistsDirectory,
    Verdict Verdict,
    ValueOutcome Value,
    IReadOnlyList<string> Undefined);

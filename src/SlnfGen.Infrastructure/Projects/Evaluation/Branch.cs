namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One When branch of a Choose, with its condition and body.
/// </summary>
/// <param name="ConditionText">The condition text of the When, or null when it has none.</param>
/// <param name="Body">The statements of the branch.</param>
internal sealed record Branch(string? ConditionText, IReadOnlyList<Statement> Body);

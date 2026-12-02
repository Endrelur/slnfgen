namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A group that is performed when its condition holds. Its statements are of the group's kind.
/// </summary>
/// <param name="Kind">The kind of the group.</param>
/// <param name="ConditionText">The condition text of the group, or null when it has none.</param>
/// <param name="Body">The statements of the group.</param>
/// <param name="Line">The line of the group.</param>
internal sealed record BlockStatement(BlockKind Kind, string? ConditionText, IReadOnlyList<Statement> Body, int Line)
    : Statement(Line);

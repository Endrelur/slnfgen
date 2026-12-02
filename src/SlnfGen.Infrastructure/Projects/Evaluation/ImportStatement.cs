namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// An import element, or an import that the evaluator adds for the SDK files that a project or an SDK implies.
/// </summary>
/// <param name="Kind">The kind of import.</param>
/// <param name="ProjectText">The path text of the import, trimmed. Empty for an import the evaluator adds.</param>
/// <param name="ConditionText">The condition text of the import, or null.</param>
/// <param name="Line">The line of the element, or 0 for an import the evaluator adds.</param>
internal sealed record ImportStatement(ImportKind Kind, string ProjectText, string? ConditionText, int Line) : Statement(Line);

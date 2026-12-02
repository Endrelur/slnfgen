namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property assignment, as written. Its value and condition are parsed only when the evaluator needs them.
/// </summary>
/// <param name="Name">The property name.</param>
/// <param name="ValueText">The value text, trimmed.</param>
/// <param name="ConditionText">The condition text, or null when the element has none.</param>
/// <param name="Line">The line of the element.</param>
internal sealed record PropertyStatement(string Name, string ValueText, string? ConditionText, int Line) : Statement(Line);

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A ProjectReference item, as written.
/// </summary>
/// <param name="Action">What the item does.</param>
/// <param name="ValueText">The Include, Update or Remove text, trimmed, or null for a missing one.</param>
/// <param name="ExcludeText">The Exclude text, trimmed, or null.</param>
/// <param name="ConditionText">The condition text of the item, or null.</param>
/// <param name="Line">The line of the element.</param>
internal sealed record ItemStatement(
    ItemAction Action,
    string? ValueText,
    string? ExcludeText,
    string? ConditionText,
    int Line) : Statement(Line);

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A ProjectReference item.
/// </summary>
/// <param name="Action">What the item does.</param>
/// <param name="Value">The Include, Update or Remove text, parsed, or null for a missing one.</param>
/// <param name="Exclude">The Exclude text, parsed, or null.</param>
/// <param name="Condition">The condition of the item, or null.</param>
/// <param name="Line">The line of the element.</param>
internal sealed record ItemStatement(
    ItemAction Action,
    Template? Value,
    Template? Exclude,
    ConditionNode? Condition,
    int Line) : Statement(Line);

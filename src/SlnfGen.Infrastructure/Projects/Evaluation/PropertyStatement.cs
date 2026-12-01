namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property assignment.
/// </summary>
/// <param name="Name">The property name.</param>
/// <param name="Value">The value text, parsed.</param>
/// <param name="Condition">The condition of the assignment, or null.</param>
/// <param name="Line">The line of the element.</param>
internal sealed record PropertyStatement(string Name, Template Value, ConditionNode? Condition, int Line) : Statement(Line);

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A property statement with its condition and its value parsed.
/// </summary>
/// <param name="Statement">The statement.</param>
/// <param name="Condition">The parsed condition, or null when the statement has none.</param>
/// <param name="Value">The parsed value.</param>
internal readonly record struct ParsedProperty(PropertyStatement Statement, ParsedCondition? Condition, Template Value);

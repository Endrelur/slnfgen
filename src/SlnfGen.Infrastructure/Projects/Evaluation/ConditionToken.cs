namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One token of a condition.
/// </summary>
/// <param name="Kind">The kind of token.</param>
/// <param name="Text">The text: the operand without its quotes, the operator, or the name of the function.</param>
/// <param name="Argument">The argument text of a call, or null.</param>
internal readonly record struct ConditionToken(ConditionTokenKind Kind, string Text, string? Argument);

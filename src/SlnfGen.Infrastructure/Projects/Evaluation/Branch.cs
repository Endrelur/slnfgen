namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One branch of a Choose: a When with its condition and body, or the Otherwise body.
/// </summary>
/// <param name="Condition">The condition of a When, or null for the Otherwise branch.</param>
/// <param name="Body">The statements of the branch.</param>
internal sealed record Branch(ConditionNode? Condition, IReadOnlyList<Statement> Body);

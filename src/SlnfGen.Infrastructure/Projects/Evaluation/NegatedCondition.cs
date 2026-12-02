namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The negation of a condition, written with !.
/// </summary>
/// <param name="Operand">The condition that is negated.</param>
internal sealed record NegatedCondition(ConditionNode Operand) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        return Operand.Evaluate(scope).Negate();
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        Operand.AddReadNames(names);
    }
}

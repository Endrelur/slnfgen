namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The conjunction of two conditions, written with and. The right side is not evaluated when the left is false.
/// </summary>
/// <param name="Left">The left condition.</param>
/// <param name="Right">The right condition.</param>
internal sealed record ConjunctionCondition(ConditionNode Left, ConditionNode Right) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        Verdict left = Left.Evaluate(scope);
        return left.IsFalse ? left : Verdict.And(left, Right.Evaluate(scope));
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        Left.AddReadNames(names);
        Right.AddReadNames(names);
    }
}

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The disjunction of two conditions, written with or. The right side is not evaluated when the left is true.
/// </summary>
/// <param name="Left">The left condition.</param>
/// <param name="Right">The right condition.</param>
internal sealed record DisjunctionCondition(ConditionNode Left, ConditionNode Right) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        Verdict left = Left.Evaluate(scope);
        return left.IsTrue ? left : Verdict.Or(left, Right.Evaluate(scope));
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        Left.AddReadNames(names);
        Right.AddReadNames(names);
    }
}

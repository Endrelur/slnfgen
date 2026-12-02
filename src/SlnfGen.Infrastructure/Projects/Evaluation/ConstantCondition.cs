namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A condition that is decided, or that could not be parsed and is therefore unknown.
/// </summary>
/// <param name="Value">The fixed verdict.</param>
internal sealed record ConstantCondition(Verdict Value) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        return Value;
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        // A constant reads nothing.
    }
}

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// An operand used on its own, which must hold true or false.
/// </summary>
/// <param name="Operand">The operand.</param>
internal sealed record BooleanCondition(Template Operand) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        ValueOutcome value = scope.Expander.Expand(Operand, scope.File, scope.Line);
        if (!value.IsKnown)
        {
            return Verdict.Unknown(value.Reason);
        }

        string text = value.Text!.Trim();
        if (text.Length == 0 || text.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return Verdict.False;
        }

        if (text.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return Verdict.True;
        }

        return Verdict.Unknown($"'{text}' is not true or false");
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        names.AddRange(Operand.ReadNames);
    }
}

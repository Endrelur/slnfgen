using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A comparison of two operands. Equality compares text without case sensitivity. The ordering operators compare numbers when
/// both sides parse as numbers, and versions when both parse as versions; otherwise the comparison is unknown.
/// </summary>
/// <param name="Operator">The comparison operator.</param>
/// <param name="Left">The left operand.</param>
/// <param name="Right">The right operand.</param>
internal sealed record ComparisonCondition(ComparisonOperator Operator, Template Left, Template Right) : ConditionNode
{
    /// <inheritdoc />
    public override Verdict Evaluate(ConditionScope scope)
    {
        ValueOutcome left = scope.Expander.Expand(Left, scope.File, scope.Line);
        if (!left.IsKnown)
        {
            return Verdict.Unknown(left.Reason);
        }

        ValueOutcome right = scope.Expander.Expand(Right, scope.File, scope.Line);
        if (!right.IsKnown)
        {
            return Verdict.Unknown(right.Reason);
        }

        return Operator switch
        {
            ComparisonOperator.Equal => Verdict.Of(string.Equals(left.Text, right.Text, StringComparison.OrdinalIgnoreCase)),
            ComparisonOperator.NotEqual => Verdict.Of(!string.Equals(left.Text, right.Text, StringComparison.OrdinalIgnoreCase)),
            _ => OrderingVerdict(Operator, left.Text!, right.Text!),
        };
    }

    private static Verdict OrderingVerdict(ComparisonOperator comparison, string left, string right)
    {
        if (double.TryParse(left, NumberStyles.Float, CultureInfo.InvariantCulture, out double leftNumber)
            && double.TryParse(right, NumberStyles.Float, CultureInfo.InvariantCulture, out double rightNumber))
        {
            return Verdict.Of(Holds(comparison, leftNumber.CompareTo(rightNumber)));
        }

        if (Version.TryParse(left, out Version? leftVersion) && Version.TryParse(right, out Version? rightVersion))
        {
            return Verdict.Of(Holds(comparison, leftVersion.CompareTo(rightVersion)));
        }

        return Verdict.Unknown($"'{left}' and '{right}' are not both numbers or versions");
    }

    private static bool Holds(ComparisonOperator comparison, int order)
    {
        return comparison switch
        {
            ComparisonOperator.Less => order < 0,
            ComparisonOperator.LessOrEqual => order <= 0,
            ComparisonOperator.Greater => order > 0,
            _ => order >= 0,
        };
    }

    /// <inheritdoc />
    public override void AddReadNames(List<string> names)
    {
        names.AddRange(Left.ReadNames);
        names.AddRange(Right.ReadNames);
    }
}

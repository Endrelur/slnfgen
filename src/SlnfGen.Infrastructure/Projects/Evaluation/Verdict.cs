namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The outcome of a condition, with the reason when it is unknown. The logical operators follow MSBuild's rules for and and
/// or, with unknown values carried through: a false operand decides an and, a true operand decides an or.
/// </summary>
/// <param name="State">True, false or unknown.</param>
/// <param name="Reason">Why the condition is unknown. Empty when it is decided.</param>
internal readonly record struct Verdict(TriState State, string Reason)
{
    /// <summary>
    /// Gets the verdict of a condition that holds.
    /// </summary>
    public static Verdict True { get; } = new(TriState.True, string.Empty);

    /// <summary>
    /// Gets the verdict of a condition that does not hold.
    /// </summary>
    public static Verdict False { get; } = new(TriState.False, string.Empty);

    /// <summary>
    /// Gets whether the condition holds.
    /// </summary>
    public bool IsTrue => State == TriState.True;

    /// <summary>
    /// Gets whether the condition does not hold.
    /// </summary>
    public bool IsFalse => State == TriState.False;

    /// <summary>
    /// Gets whether the evaluator cannot decide the condition.
    /// </summary>
    public bool IsUnknown => State == TriState.Unknown;

    /// <summary>
    /// Creates the verdict of a condition that cannot be decided.
    /// </summary>
    /// <param name="reason">The reason, which is shown to the user.</param>
    /// <returns>The unknown verdict.</returns>
    public static Verdict Unknown(string reason)
    {
        return new Verdict(TriState.Unknown, reason);
    }

    /// <summary>
    /// Creates the verdict of a decided condition.
    /// </summary>
    /// <param name="value">Whether the condition holds.</param>
    /// <returns>True or false.</returns>
    public static Verdict Of(bool value)
    {
        return value ? True : False;
    }

    /// <summary>
    /// Combines two conditions with and.
    /// </summary>
    /// <param name="left">The first condition.</param>
    /// <param name="right">The second condition.</param>
    /// <returns>False when either is false, unknown when either is unknown and none is false, otherwise true.</returns>
    public static Verdict And(Verdict left, Verdict right)
    {
        if (left.IsFalse || right.IsFalse)
        {
            return False;
        }

        return left.IsUnknown ? left : right;
    }

    /// <summary>
    /// Combines two conditions with or.
    /// </summary>
    /// <param name="left">The first condition.</param>
    /// <param name="right">The second condition.</param>
    /// <returns>True when either is true, unknown when either is unknown and none is true, otherwise false.</returns>
    public static Verdict Or(Verdict left, Verdict right)
    {
        if (left.IsTrue || right.IsTrue)
        {
            return True;
        }

        return left.IsUnknown ? left : right;
    }

    /// <summary>
    /// Negates a condition. An unknown condition stays unknown.
    /// </summary>
    /// <returns>The negated verdict.</returns>
    public Verdict Negate()
    {
        return State switch
        {
            TriState.True => False,
            TriState.False => True,
            _ => this,
        };
    }
}

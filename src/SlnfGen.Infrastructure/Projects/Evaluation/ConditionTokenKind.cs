namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The kinds of token in a condition.
/// </summary>
internal enum ConditionTokenKind
{
    /// <summary>
    /// A value: a quoted text, a property reference, or a bare word.
    /// </summary>
    Operand,

    /// <summary>
    /// A comparison operator.
    /// </summary>
    Comparison,

    /// <summary>
    /// The word and.
    /// </summary>
    And,

    /// <summary>
    /// The word or.
    /// </summary>
    Or,

    /// <summary>
    /// The negation mark.
    /// </summary>
    Not,

    /// <summary>
    /// An opening parenthesis.
    /// </summary>
    Open,

    /// <summary>
    /// A closing parenthesis.
    /// </summary>
    Close,

    /// <summary>
    /// A call of Exists or of another function, with its argument text.
    /// </summary>
    Call,

    /// <summary>
    /// The end of the condition.
    /// </summary>
    End,
}

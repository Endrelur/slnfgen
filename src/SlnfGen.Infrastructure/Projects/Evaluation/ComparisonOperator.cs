namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The comparison operators of a condition.
/// </summary>
internal enum ComparisonOperator
{
    /// <summary>
    /// Text equality, without case sensitivity.
    /// </summary>
    Equal,

    /// <summary>
    /// Text inequality, without case sensitivity.
    /// </summary>
    NotEqual,

    /// <summary>
    /// Less than, numerically or by version.
    /// </summary>
    Less,

    /// <summary>
    /// Less than or equal, numerically or by version.
    /// </summary>
    LessOrEqual,

    /// <summary>
    /// Greater than, numerically or by version.
    /// </summary>
    Greater,

    /// <summary>
    /// Greater than or equal, numerically or by version.
    /// </summary>
    GreaterOrEqual,
}

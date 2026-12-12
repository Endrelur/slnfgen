namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The three values a condition can have. Unknown is kept apart from false, so that a condition the evaluator cannot decide
/// is reported and never drops a reference.
/// </summary>
internal enum TriState
{
    /// <summary>
    /// The condition is false.
    /// </summary>
    False,

    /// <summary>
    /// The condition is true.
    /// </summary>
    True,

    /// <summary>
    /// The evaluator cannot decide the condition.
    /// </summary>
    Unknown,
}

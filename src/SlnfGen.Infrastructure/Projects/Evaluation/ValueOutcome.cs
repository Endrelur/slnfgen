using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The text of an expanded value, or the reason it could not be decided. An undefined property is not unknown: it expands to
/// empty text, as it does in MSBuild.
/// </summary>
/// <param name="Text">The expanded text, or null when the value is unknown.</param>
/// <param name="Reason">Why the value is unknown. Empty when the text is known.</param>
/// <param name="IsTooLong">True when the value is unknown because it would be longer than the reference limit.</param>
internal readonly record struct ValueOutcome(string? Text, string Reason, bool IsTooLong = false)
{
    /// <summary>
    /// Gets whether the text is known.
    /// </summary>
    public bool IsKnown => Text is not null;

    /// <summary>
    /// Creates a known value.
    /// </summary>
    /// <param name="text">The text of the value.</param>
    /// <returns>The known value.</returns>
    public static ValueOutcome Known(string text)
    {
        return new ValueOutcome(Text: text, Reason: string.Empty);
    }

    /// <summary>
    /// Creates the unknown value of a text that would be longer than the reference limit after expansion.
    /// </summary>
    /// <returns>The unknown value, flagged as too long.</returns>
    public static ValueOutcome TooLong()
    {
        return new ValueOutcome(
            Text: null,
            Reason: $"the reference is longer than {ReferenceText.MaxFollowedLength} characters after property expansion",
            IsTooLong: true);
    }

    /// <summary>
    /// Creates a value that the evaluator cannot decide.
    /// </summary>
    /// <param name="reason">Why the value is unknown.</param>
    /// <returns>The unknown value.</returns>
    public static ValueOutcome Unknown(string reason)
    {
        return new ValueOutcome(Text: null, Reason: reason);
    }
}

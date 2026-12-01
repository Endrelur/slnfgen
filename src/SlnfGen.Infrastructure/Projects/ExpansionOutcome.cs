using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// The outcome of expanding the properties of one reference: the expanded text, or the kind and reason of the failure that
/// keeps the reference from being followed.
/// </summary>
/// <param name="Text">The expanded text, or null when the expansion failed.</param>
/// <param name="FailureKind">The kind of the failure, or null when the expansion succeeded.</param>
/// <param name="Reason">Why the expansion failed, or an empty text when it succeeded.</param>
internal sealed record ExpansionOutcome(string? Text, UnresolvedReferenceKind? FailureKind, string Reason)
{
    /// <summary>
    /// Creates the outcome of an expansion that succeeded.
    /// </summary>
    /// <param name="text">The expanded text.</param>
    /// <returns>The outcome.</returns>
    public static ExpansionOutcome Expanded(string text)
    {
        return new ExpansionOutcome(text, FailureKind: null, Reason: string.Empty);
    }

    /// <summary>
    /// Creates the outcome of an expansion that failed.
    /// </summary>
    /// <param name="kind">The kind of the failure, which decides the finding the user sees.</param>
    /// <param name="reason">Why the expansion failed.</param>
    /// <returns>The outcome.</returns>
    public static ExpansionOutcome Failed(UnresolvedReferenceKind kind, string reason)
    {
        return new ExpansionOutcome(Text: null, FailureKind: kind, Reason: reason);
    }
}

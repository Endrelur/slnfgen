using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Creates the findings that loading solutions reports, each with a stable identifier and a hint for the user.
/// </summary>
internal static class SolutionFindings
{
    /// <summary>
    /// Creates the warning for a project that references a project outside its solution.
    /// </summary>
    /// <param name="source">The referencing project.</param>
    /// <param name="target">The referenced project, which is not in the solution.</param>
    /// <returns>The finding GEN001.</returns>
    public static Finding ReferenceOutsideSolution(ProjectPath source, ProjectPath target)
    {
        return new Finding(
            Id: "GEN001",
            Severity: Severity.Warning,
            Message: $"Project '{ReferenceText.Shorten(source.Value)}' references '{ReferenceText.Shorten(target.Value)}', "
                + "which is not in the solution.",
            Hint: "A filter can only list projects of its solution. Add the referenced project to the solution.");
    }

    /// <summary>
    /// Creates the finding for a reference that the project reader could not turn into a project path. An imported file
    /// is information, because its contents are not read; every other kind is a warning.
    /// </summary>
    /// <param name="project">The project file that holds the reference.</param>
    /// <param name="reference">The reference and the reason it was skipped.</param>
    /// <returns>The finding GEN002.</returns>
    public static Finding UnresolvedReferenceIn(ProjectPath project, UnresolvedReference reference)
    {
        string location = reference.Line > 0 ? $" (line {reference.Line})" : string.Empty;
        string subject = $"Reference '{ReferenceText.Shorten(reference.Include)}' in "
            + $"'{ReferenceText.Shorten(project.Value)}'{location}";
        return new Finding(
            Id: "GEN002",
            Severity: SeverityOf(reference.Kind),
            Message: MessageOf(subject, reference),
            Hint: HintOf(reference.Kind));
    }

    private static string MessageOf(string subject, UnresolvedReference reference)
    {
        // A conditioned reference is kept, so the message must not say that it was not resolved.
        if (reference.Kind == UnresolvedReferenceKind.Condition)
        {
            return $"{subject} has a Condition that is not evaluated; the reference is kept.";
        }

        return $"{subject} is not resolved: {reference.Reason}";
    }

    private static Severity SeverityOf(UnresolvedReferenceKind kind)
    {
        if (kind == UnresolvedReferenceKind.Import)
        {
            return Severity.Info;
        }

        return Severity.Warning;
    }

    private static string HintOf(UnresolvedReferenceKind kind)
    {
        if (kind == UnresolvedReferenceKind.Import)
        {
            return "slnfgen does not read imported files, so a project reference declared there is not in the graph. "
                + "Reference the project directly if a filter needs it.";
        }

        if (kind == UnresolvedReferenceKind.Condition)
        {
            return "Kept: the condition is not evaluated, so the reference counts even if the condition is false.";
        }

        return "Generation skipped this reference, so a filter may lack a dependency. Use a literal path.";
    }

    /// <summary>
    /// Creates the error for a project file that could not be read.
    /// </summary>
    /// <param name="project">The project whose file could not be read.</param>
    /// <param name="error">The failure the reader returned.</param>
    /// <returns>The finding GEN003.</returns>
    public static Finding ProjectUnreadable(ProjectPath project, Error error)
    {
        return new Finding(
            Id: "GEN003",
            Severity: Severity.Error,
            Message: $"Project '{ReferenceText.Shorten(project.Value)}' could not be read: {error.Message}",
            Hint: "Its references are unknown, so filters that depend on it may be incomplete. Fix the project file.");
    }
}

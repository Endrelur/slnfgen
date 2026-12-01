using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Creates the findings that the generate pipeline reports, each with a stable identifier and a hint for the user.
/// </summary>
internal static class GenerationFindings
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
            Message: $"Project '{source}' references '{target}', which is not in the solution.",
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
        return new Finding(
            Id: "GEN002",
            Severity: SeverityOf(reference.Kind),
            Message: $"Reference '{reference.Include}' in '{project}'{location} is not resolved: {reference.Reason}",
            Hint: HintOf(reference.Kind));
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
            Message: $"Project '{project}' could not be read: {error.Message}",
            Hint: "Its references are unknown, so filters that depend on it may be incomplete. Fix the project file.");
    }

    /// <summary>
    /// Creates the warning for a filter file that exists but cannot be read, so it is treated as missing.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <param name="error">The failure the store returned.</param>
    /// <returns>The finding GEN004.</returns>
    public static Finding FilterFileUnreadable(string path, Error error)
    {
        return new Finding(
            Id: "GEN004",
            Severity: Severity.Warning,
            Message: $"Filter file '{path}' could not be read: {error.Message} It is treated as missing.",
            Hint: "Writing the filter replaces the file. Keep a copy if the file should not be replaced.");
    }
}

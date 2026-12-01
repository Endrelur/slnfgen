using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Collects what the evaluation of one project could not decide: the undefined properties, the references in the project file
/// that are skipped, and the constructs and files that the evaluator notes. The findings keep the order of the evaluation.
/// </summary>
/// <param name="solutionDirectory">The folder that the reported paths are relative to.</param>
internal sealed class EvaluationDiagnostics(ProjectPath solutionDirectory)
{
    private readonly List<UnresolvedReference> findings = [];
    private readonly HashSet<string> undefinedNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the findings, in the order they were made.
    /// </summary>
    public IReadOnlyList<UnresolvedReference> Findings => findings;

    /// <summary>
    /// Records a property that is used but not defined. It counts as empty, and each name is recorded once per project.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="file">The file where the property is first used.</param>
    /// <param name="line">The line of that use.</param>
    public void Undefined(string name, SourceFile file, int line)
    {
        if (undefinedNames.Add(name))
        {
            findings.Add(new UnresolvedReference(
                Include: name,
                Reason: $"first used in '{Display(file.FullPath)}' (line {line})",
                Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
                Line: line));
        }
    }

    /// <summary>
    /// Records a reference in the project file that cannot become a project path, with the kind that the user sees.
    /// </summary>
    /// <param name="kind">The kind of the reference.</param>
    /// <param name="text">The reference text.</param>
    /// <param name="reason">Why it is skipped.</param>
    /// <param name="line">The line of the element.</param>
    public void Reference(UnresolvedReferenceKind kind, string text, string reason, int line)
    {
        findings.Add(new UnresolvedReference(Include: text, Reason: reason, Kind: kind, Line: line));
    }

    /// <summary>
    /// Records a construct or a file that the evaluator notes at a location, such as an unknown condition or an unreadable import.
    /// The file is named by its path relative to the solution.
    /// </summary>
    /// <param name="kind">The kind of the note.</param>
    /// <param name="fullPath">The full path of the file where the construct is.</param>
    /// <param name="line">The line of the construct, or 0 when it is not known.</param>
    /// <param name="reason">What could not be decided.</param>
    public void Note(UnresolvedReferenceKind kind, string fullPath, int line, string reason)
    {
        findings.Add(new UnresolvedReference(Include: Display(fullPath), Reason: reason, Kind: kind, Line: line));
    }

    /// <summary>
    /// Describes a full path relative to the solution folder, as the findings show it.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>The path relative to the solution.</returns>
    public string Display(string fullPath)
    {
        return ProjectPath.Relative(solutionDirectory, ProjectPath.From(fullPath)).Value;
    }
}

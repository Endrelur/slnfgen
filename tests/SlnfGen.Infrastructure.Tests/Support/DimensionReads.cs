using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads projects of a hand-made repository in a given run, so that a test can count the evaluations of the run and compare
/// a shared run with runs of their own.
/// </summary>
internal static class DimensionReads
{
    /// <summary>
    /// Reads a project with imports followed, in a run.
    /// </summary>
    /// <param name="solution">The folder of the repository.</param>
    /// <param name="run">The run.</param>
    /// <param name="path">The project, relative to the folder.</param>
    /// <param name="properties">The configured properties, or null for none.</param>
    /// <returns>The references of the project.</returns>
    public static ProjectReferences Read(
        TempDirectory solution,
        EvaluationRun run,
        string path,
        IReadOnlyDictionary<string, string>? properties = null)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.FullPath,
            Project: ProjectPath.From(path),
            Properties: properties ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return ResultAssertions.ValueOf(new ProjectReferenceReader(new ImportIndex(), run, followImports: true).Read(request));
    }

    /// <summary>
    /// Gets the resolved references in ordinal order, with forward slashes.
    /// </summary>
    /// <param name="references">The references of a project.</param>
    /// <returns>The paths.</returns>
    public static List<string> Sorted(ProjectReferences references)
    {
        return [.. references.Resolved.Select(path => PathAssertions.Normalized(path.Value)).Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Gets the names of the undefined properties that the project reports.
    /// </summary>
    /// <param name="references">The references of a project.</param>
    /// <returns>The names.</returns>
    public static List<string> UndefinedNames(ProjectReferences references)
    {
        return [.. references.Unresolved
            .Where(finding => finding.Kind == UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Select(finding => finding.Include)];
    }

    /// <summary>
    /// Gets the references and the findings of a project as text, in ordinal order, to compare two reads.
    /// </summary>
    /// <param name="references">The references of a project.</param>
    /// <returns>The lines.</returns>
    public static List<string> Snapshot(ProjectReferences references)
    {
        IEnumerable<string> findings = references.Unresolved
            .Select(finding => $"{finding.Kind} {finding.Include} {finding.Line} {finding.Reason}")
            .Order(StringComparer.Ordinal);
        return [.. Sorted(references), .. findings];
    }
}

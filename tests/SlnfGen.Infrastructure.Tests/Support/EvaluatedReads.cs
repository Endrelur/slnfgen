using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads projects with imported files followed, and describes the edges and findings of the result, so that each evaluation
/// test states only what it checks.
/// </summary>
internal static class EvaluatedReads
{
    /// <summary>
    /// Reads one project with imported files followed.
    /// </summary>
    /// <param name="solution">The folder that holds the solution in the test.</param>
    /// <param name="projectPath">The project path relative to the solution folder.</param>
    /// <param name="properties">The configuration properties, or null for none.</param>
    /// <returns>The references of the project.</returns>
    public static ProjectReferences Read(
        TempDirectory solution,
        string projectPath,
        IReadOnlyDictionary<string, string>? properties = null)
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, projectPath, properties, followImports: true));
    }

    /// <summary>
    /// Reads a project with the imported files followed and the facts of the evidence kept, as a run with a JSON report does.
    /// </summary>
    /// <param name="solution">The solution folder.</param>
    /// <param name="projectPath">The project, relative to the solution folder.</param>
    /// <returns>The references, with their facts.</returns>
    public static ProjectReferences ReadWithEvidence(TempDirectory solution, string projectPath)
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, projectPath, followImports: true, collectEvidence: true));
    }

    /// <summary>
    /// Lists the solution-relative paths of the edges, in the order the reader produced them.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <returns>The edge paths.</returns>
    public static List<string> Edges(ProjectReferences references)
    {
        return references.Resolved.Select(path => path.Value).ToList();
    }

    /// <summary>
    /// Lists the unresolved references of one kind.
    /// </summary>
    /// <param name="references">The references of one project.</param>
    /// <param name="kind">The kind to keep.</param>
    /// <returns>The references of that kind.</returns>
    public static List<UnresolvedReference> Findings(ProjectReferences references, UnresolvedReferenceKind kind)
    {
        return references.Unresolved.Where(reference => reference.Kind == kind).ToList();
    }

    /// <summary>
    /// Builds a configuration property dictionary from name and value pairs.
    /// </summary>
    /// <param name="pairs">The names and values.</param>
    /// <returns>The dictionary, compared without case.</returns>
    public static IReadOnlyDictionary<string, string> Properties(params (string Name, string Value)[] pairs)
    {
        return pairs.ToDictionary(pair => pair.Name, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Wraps the body of an SDK-style project.
    /// </summary>
    /// <param name="body">The elements inside the project root.</param>
    /// <returns>The project document.</returns>
    public static string SdkProject(string body)
    {
        return "<Project Sdk=\"Microsoft.NET.Sdk\">\n" + body + "\n</Project>\n";
    }

    /// <summary>
    /// Wraps the body of a file without an Sdk attribute, as a Directory.Build file or a plain project is written.
    /// </summary>
    /// <param name="body">The elements inside the root.</param>
    /// <returns>The document.</returns>
    public static string PlainFile(string body)
    {
        return "<Project>\n" + body + "\n</Project>\n";
    }
}

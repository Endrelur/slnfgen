using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.TestSupport;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Runs the project reference reader against a project written into a test solution folder.
/// </summary>
internal static class ProjectReads
{
    /// <summary>
    /// Reads the references of one project, with the solution folder as the root of the request.
    /// </summary>
    /// <param name="solutionDirectory">The folder that holds the solution in the test.</param>
    /// <param name="projectPath">The project path relative to the solution folder.</param>
    /// <param name="properties">The user property values, or null for none.</param>
    /// <param name="followImports">Whether the imported files are followed. False reads the project files only, as 0.1.x did.</param>
    /// <param name="solutionProjects">The projects of the solution, or null to keep every wildcard match.</param>
    /// <param name="collectEvidence">Whether the facts that the evidence of a finding names are kept, as for a JSON report.</param>
    /// <returns>The reader's result.</returns>
    public static Result<ProjectReferences> Read(
        TempDirectory solutionDirectory,
        string projectPath,
        IReadOnlyDictionary<string, string>? properties = null,
        bool followImports = false,
        IReadOnlySet<ProjectPath>? solutionProjects = null,
        bool collectEvidence = false)
    {
        IProjectReferenceReader reader = new ProjectReferenceReaderFactory().Create(followImports: followImports, collectEvidence: collectEvidence);
        var request = new ProjectReadRequest(
            SolutionDirectory: solutionDirectory.FullPath,
            Project: ProjectPath.From(projectPath),
            Properties: properties ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
            SolutionProjects: solutionProjects);
        return reader.Read(request);
    }

    /// <summary>
    /// Lists the path text of each project, in order, so assertions read as plain strings.
    /// </summary>
    /// <param name="paths">The project paths to describe.</param>
    /// <returns>The path text of each project.</returns>
    public static IReadOnlyList<string> TextOf(IEnumerable<ProjectPath> paths)
    {
        return paths.Select(path => path.Value).ToList();
    }
}

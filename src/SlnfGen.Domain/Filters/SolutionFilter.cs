using SlnfGen.Domain.Projects;

namespace SlnfGen.Domain.Filters;

/// <summary>
/// The content of a generated solution filter: which solution it opens and which projects it lists.
/// </summary>
/// <param name="SolutionPath">The solution path, relative to the filter file.</param>
/// <param name="Projects">The listed projects, relative to the solution directory.</param>
public sealed record SolutionFilter(string SolutionPath, IReadOnlyList<ProjectPath> Projects)
{
    /// <summary>
    /// Creates a filter with its projects sorted and deduplicated, so equal inputs always produce equal files.
    /// </summary>
    /// <param name="solutionPath">The solution path, relative to the filter file.</param>
    /// <param name="projects">The projects to list, in any order and possibly repeated.</param>
    /// <returns>The filter.</returns>
    public static SolutionFilter Create(string solutionPath, IEnumerable<ProjectPath> projects)
    {
        var sortedProjects = projects
            .OrderBy(project => project.Value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(project => project.Value, StringComparer.Ordinal)
            .Distinct()
            .ToList();

        return new SolutionFilter(SolutionPath: solutionPath, Projects: sortedProjects);
    }
}

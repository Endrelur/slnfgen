using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Converts the project paths that a solution lists into paths relative to the solution folder, in a stable order without
/// duplicates. Both solution readers end here, so a project is normalised by one rule.
/// </summary>
internal static class SolutionProjectList
{
    /// <summary>
    /// Lists the projects of a solution as paths relative to its folder.
    /// </summary>
    /// <param name="projectPaths">The Path of each listed project as the solution writes it, with either separator. Solution
    /// folders are not included.</param>
    /// <param name="solutionDirectory">The full path of the folder that holds the solution file.</param>
    /// <returns>The project paths, sorted ignoring case and without duplicates.</returns>
    public static List<ProjectPath> From(IEnumerable<string> projectPaths, string solutionDirectory)
    {
        var directory = ProjectPath.From(solutionDirectory);
        return projectPaths
            .Select(path => ProjectPath.Relative(directory, directory.Combine(path)))
            .Distinct()
            .OrderBy(path => path.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

using SlnfGen.Domain.Projects;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Converts the projects that the solution library reports into project paths relative to the solution folder, in a
/// stable order without duplicates.
/// </summary>
internal static class SolutionProjectList
{
    /// <summary>
    /// Lists the projects of a solution as paths relative to its folder.
    /// </summary>
    /// <param name="library">The solution as the library parsed it. The library lists solution folders separately, so
    /// only projects appear here.</param>
    /// <param name="solutionDirectory">The full path of the folder that holds the solution file.</param>
    /// <returns>The project paths, sorted ignoring case and without duplicates.</returns>
    public static List<ProjectPath> From(LibrarySolution library, string solutionDirectory)
    {
        var directory = ProjectPath.From(solutionDirectory);
        return library.SolutionProjects
            .Select(project => ProjectPath.Relative(directory, directory.Combine(project.FilePath)))
            .Distinct()
            .OrderBy(path => path.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Two filters over the same solution that differ by its last project, written to one scratch folder. The benchmarks
/// alternate between them so that a write always changes the file.
/// </summary>
/// <param name="FilePath">The full path of the filter file that the benchmarks write.</param>
/// <param name="Everything">The filter that lists every project of the solution.</param>
/// <param name="AllButLast">The same filter without its last project.</param>
internal sealed record FilterPair(string FilePath, SolutionFilter Everything, SolutionFilter AllButLast)
{
    /// <summary>
    /// Builds the pair for a loaded solution and creates the scratch folder that holds the file.
    /// </summary>
    /// <param name="loaded">The solution whose projects the filters list.</param>
    /// <param name="folder">The scratch folder the file is written to.</param>
    /// <returns>The pair, with the solution path written relative to the folder.</returns>
    public static FilterPair Create(LoadedSolution loaded, string folder)
    {
        Directory.CreateDirectory(folder);
        string solutionFromFilter = Path.GetRelativePath(folder, loaded.Fixture.SolutionPath).Replace('\\', '/');
        List<ProjectPath> projects = [.. loaded.Model.Projects];
        return new FilterPair(
            FilePath: Path.Combine(folder, "everything.slnf"),
            Everything: SolutionFilter.Create(solutionPath: solutionFromFilter, projects: projects),
            AllButLast: SolutionFilter.Create(solutionPath: solutionFromFilter, projects: projects.SkipLast(1)));
    }
}

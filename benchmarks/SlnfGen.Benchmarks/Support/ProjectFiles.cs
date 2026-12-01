using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Lists the project files of a fixture solution as full paths, in the order the solution lists them.
/// </summary>
internal static class ProjectFiles
{
    /// <summary>
    /// Gets the full path of every project file of a fixture's root solution.
    /// </summary>
    /// <param name="repo">The fixture name, such as sdk.</param>
    /// <returns>The full paths.</returns>
    public static string[] Of(string repo)
    {
        FixtureSolution fixture = FixtureFiles.Get(repo);
        string folder = Path.GetDirectoryName(fixture.SolutionPath)!;
        Result<SolutionModel> read = new SolutionReader().Read(fixture.SolutionPath);
        read.TryGetValue(out SolutionModel? model);
        return [.. model!.Projects.Select(project => Path.Combine(folder, project.Value))];
    }
}

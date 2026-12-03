using Shouldly;
using System.Text.Json;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Runs the current build on a solution with one filter per project, each with its dependencies, and reads the projects of
/// every filter. The paths are relative to the solution folder, with forward slashes.
/// </summary>
internal static class FilterClosures
{
    /// <summary>
    /// Runs the build and reads the closure of each start.
    /// </summary>
    /// <param name="solution">The full path of the solution.</param>
    /// <param name="projects">The starts, relative to the solution folder, in the order of the filters.</param>
    /// <param name="properties">The configured properties.</param>
    /// <param name="workspace">The folder that receives the configuration and the filters.</param>
    /// <returns>The members of each start's filter, keyed by the start.</returns>
    public static Dictionary<string, HashSet<string>> Of(
        string solution,
        IReadOnlyList<string> projects,
        IReadOnlyDictionary<string, string> properties,
        string workspace)
    {
        string solutionFolder = Path.GetDirectoryName(solution)!;
        var filters = new List<object>();
        for (int index = 0; index < projects.Count; index++)
        {
            filters.Add(new
            {
                name = FilterName(index),
                output = new
                {
                    directory = workspace
                },
                include = new[] { new { project = projects[index], withDependencies = true } },
            });
        }

        string configPath = Path.Combine(workspace, "slnfgen.json");
        File.WriteAllText(configPath, JsonSerializer.Serialize(new
        {
            solution,
            properties,
            filters
        }));
        CliRun run = CliRunner.Run(["generate", configPath, "--format", "json", "--no-animation"]);
        run.ExitCode.ShouldBe(0, run.StandardError);

        var closures = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        for (int index = 0; index < projects.Count; index++)
        {
            var filter = SlnfFile.Read(Path.Combine(workspace, FilterName(index) + ".slnf"));
            closures[projects[index]] = filter.Solution.Projects
                .Select(path => Relative(solutionFolder, path))
                .ToHashSet(StringComparer.Ordinal);
        }

        return closures;
    }

    private static string FilterName(int index)
    {
        return "p" + index.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string Relative(string solutionFolder, string path)
    {
        string full = Path.GetFullPath(Path.Combine(solutionFolder, path.Replace('\\', '/')));
        return Path.GetRelativePath(solutionFolder, full).Replace('\\', '/');
    }
}

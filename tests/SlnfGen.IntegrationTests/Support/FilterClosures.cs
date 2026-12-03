using Shouldly;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Runs the current build on a solution with one filter per project, each with its dependencies, and reads the projects of
/// every filter. The paths are relative to the solution folder, with forward slashes.
/// </summary>
internal static class FilterClosures
{
    private static readonly Regex Gen010Message = new(
        "^Reference '(?<target>[^']+)' in '(?<project>[^']+)' is kept",
        RegexOptions.CultureInvariant | RegexOptions.Compiled,
        TimeSpan.FromSeconds(5));

    /// <summary>
    /// Runs the build, reads the closure of each start, and reads the GEN010 findings: the edges that exist only under some operating systems.
    /// </summary>
    /// <param name="solution">The full path of the solution.</param>
    /// <param name="projects">The starts, relative to the solution folder, in the order of the filters.</param>
    /// <param name="properties">The configured properties.</param>
    /// <param name="workspace">The folder that receives the configuration and the filters.</param>
    /// <returns>The members of each start's filter, keyed by the start, and the GEN010 edges of the run.</returns>
    public static FilterClosureRun Of(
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

        return new FilterClosureRun(closures, OperatingSystemEdgesOf(run.StandardOutput));
    }

    /// <summary>
    /// Reads the GEN010 findings of the JSON report: one edge per finding, from the project named in the message to the target.
    /// </summary>
    /// <param name="report">The JSON report of the run.</param>
    /// <returns>The edges, with the paths as the report writes them (relative to the solution folder).</returns>
    private static List<OperatingSystemEdge> OperatingSystemEdgesOf(string report)
    {
        using var document = JsonDocument.Parse(report);
        List<OperatingSystemEdge> edges = new();
        foreach (JsonElement finding in document.RootElement.GetProperty("findings").EnumerateArray())
        {
            if (!string.Equals(finding.GetProperty("id").GetString(), "GEN010", StringComparison.Ordinal))
            {
                continue;
            }

            Match match = Gen010Message.Match(finding.GetProperty("message").GetString() ?? string.Empty);
            match.Success.ShouldBeTrue("a GEN010 message names its target and its project");
            edges.Add(new OperatingSystemEdge(match.Groups["project"].Value, match.Groups["target"].Value));
        }

        return edges;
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

using System.Text.Json;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Writes the configuration that the benchmarks run, with the four standard filters that the integration tests use, into
/// a scratch folder. Solution and property paths are absolute, so the folder does not matter to the run.
/// </summary>
internal static class BenchmarkWorkspace
{
    private const string FilterFolder = "filters";
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true };

    /// <summary>
    /// Writes the standard configuration for one fixture and returns the path of the configuration file.
    /// </summary>
    /// <param name="fixture">The fixture whose solution and central project the filters use.</param>
    /// <returns>The full path of the configuration file.</returns>
    public static string WriteStandardConfig(FixtureSolution fixture)
    {
        string folder = Path.Combine(Path.GetTempPath(), "slnfgen-benchmarks", fixture.Name);
        Directory.CreateDirectory(folder);
        string configPath = Path.Combine(folder, "slnfgen.json");
        var document = new
        {
            solution = fixture.SolutionPath,
            properties = AbsoluteProperties(fixture),
            filters = StandardFilters(fixture.CentralProject),
        };
        File.WriteAllText(configPath, JsonSerializer.Serialize(document, WriteOptions));
        return configPath;
    }

    private static Dictionary<string, string> AbsoluteProperties(FixtureSolution fixture)
    {
        string solutionFolder = Path.GetDirectoryName(fixture.SolutionPath)!;
        Dictionary<string, string> values = [];
        foreach (KeyValuePair<string, string> property in fixture.Properties)
        {
            string folder = Path.GetFullPath(Path.Combine(solutionFolder, property.Value));
            values.Add(property.Key, folder.EndsWith('/') ? folder : folder + "/");
        }

        return values;
    }

    private static object[] StandardFilters(string centralProject)
    {
        var testExclusions = new[]
        {
            new { project = "**/*Test*/**", withDependencies = false },
            new { project = "**/test/**", withDependencies = false },
        };
        return
        [
            new { name = "everything", output = new { directory = FilterFolder } },
            new { name = "no-tests", output = new { directory = FilterFolder }, exclude = testExclusions },
            new
            {
                name = "one-with-deps",
                output = new { directory = FilterFolder },
                include = new[] { new { project = centralProject, withDependencies = true } },
            },
            new
            {
                name = "one-without-deps",
                output = new { directory = FilterFolder },
                include = new[] { new { project = centralProject, withDependencies = false } },
            },
        ];
    }
}

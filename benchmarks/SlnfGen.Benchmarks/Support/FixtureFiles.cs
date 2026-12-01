using System.Text.Json;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Finds the pinned fixture checkouts and their root solutions, reading the same pins that the integration tests use.
/// </summary>
internal static class FixtureFiles
{
    private const string PinsFileName = "fixtures.json";
    private const string FixturesFolderVariable = "SLNFGEN_FIXTURES_DIR";

    /// <summary>
    /// Gets the folder that holds the fixture checkouts: the environment variable when set, otherwise .fixtures at the
    /// repository root.
    /// </summary>
    public static string FixturesFolder
    {
        get
        {
            string? configured = Environment.GetEnvironmentVariable(FixturesFolderVariable);
            return string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(RepositoryRoot, ".fixtures")
                : Path.GetFullPath(configured);
        }
    }

    /// <summary>
    /// Gets the repository root, found by walking up from the benchmark assembly until the pins file is found.
    /// </summary>
    public static string RepositoryRoot
    {
        get
        {
            DirectoryInfo? folder = new(AppContext.BaseDirectory);
            while (folder is not null)
            {
                if (File.Exists(Path.Combine(folder.FullName, PinsFileName)))
                {
                    return folder.FullName;
                }

                folder = folder.Parent;
            }

            throw new DirectoryNotFoundException($"{PinsFileName} was not found above {AppContext.BaseDirectory}.");
        }
    }

    /// <summary>
    /// Reads the pin of one fixture: its root solution, its central project and the property values it needs.
    /// </summary>
    /// <param name="name">The fixture name, such as sdk.</param>
    /// <returns>The pinned fixture with the full solution path.</returns>
    public static FixtureSolution Get(string name)
    {
        string pinsPath = Path.Combine(RepositoryRoot, PinsFileName);
        using var document = JsonDocument.Parse(File.ReadAllText(pinsPath));
        JsonElement entry = document.RootElement.GetProperty(name);
        string solutionName = entry.GetProperty("solution").GetString() ?? throw new InvalidDataException(name);
        string centralProject = entry.GetProperty("centralProject").GetString() ?? throw new InvalidDataException(name);
        Dictionary<string, string> properties = [];
        foreach (JsonProperty property in entry.GetProperty("properties").EnumerateObject())
        {
            properties.Add(property.Name, property.Value.GetString() ?? string.Empty);
        }

        string solutionPath = Path.Combine(FixturesFolder, name, solutionName);
        return new FixtureSolution(
            Name: name,
            SolutionPath: solutionPath,
            CentralProject: centralProject,
            Properties: properties);
    }
}

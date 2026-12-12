using SlnfGen.TestSupport;
using System.Globalization;
using System.Text.Json;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The 0.2.0 closures of one pinned fixture, committed under Golden/closures-0.2.0: the projects of the solution, and the closure
/// of each start by the index of the start, as indexes into the projects.
/// </summary>
/// <param name="Projects">The projects of the solution, relative to the solution folder, sorted.</param>
/// <param name="Closures">The members of the closure of each start, by the index of the start.</param>
internal sealed record PinnedGolden(IReadOnlyList<string> Projects, IReadOnlyDictionary<int, int[]> Closures)
{
    private const string GoldenFolder = "closures-0.2.0";

    /// <summary>
    /// Reads the committed closures of a fixture.
    /// </summary>
    /// <param name="name">The name of the fixture, such as sdk.</param>
    /// <returns>The closures.</returns>
    public static PinnedGolden Read(string name)
    {
        string path = RepositoryFiles.PathOf("tests", "SlnfGen.IntegrationTests", "Golden", GoldenFolder, name + ".json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        List<string> projects = [.. document.RootElement.GetProperty("projects").EnumerateArray().Select(element => element.GetString()!)];
        var closures = new Dictionary<int, int[]>();
        foreach (JsonProperty start in document.RootElement.GetProperty("closures").EnumerateObject())
        {
            int index = int.Parse(start.Name, CultureInfo.InvariantCulture);
            closures[index] = [.. start.Value.EnumerateArray().Select(element => element.GetInt32())];
        }

        return new PinnedGolden(projects, closures);
    }

    /// <summary>
    /// Gets the members of the closure of a start, as project paths.
    /// </summary>
    /// <param name="start">The index of the start project.</param>
    /// <returns>The members.</returns>
    public HashSet<string> MembersOf(int start)
    {
        return Closures[start].Select(member => Projects[member]).ToHashSet(StringComparer.Ordinal);
    }
}

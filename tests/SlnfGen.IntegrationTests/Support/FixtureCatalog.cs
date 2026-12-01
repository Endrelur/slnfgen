using SlnfGen.TestSupport;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Loads the pinned fixtures from fixtures.json at the repository root.
/// </summary>
internal static class FixtureCatalog
{
    private const string PinsFileName = "fixtures.json";

    /// <summary>
    /// Gets the pin of one fixture by its name, such as sdk.
    /// </summary>
    /// <param name="name">The name of the fixture as it appears in fixtures.json.</param>
    /// <returns>The pin, or a failure that names the missing entry.</returns>
    public static FixturePin Get(string name)
    {
        Dictionary<string, FixturePin> pins = ReadAll();
        return pins.TryGetValue(name, out FixturePin? pin)
            ? pin
            : throw new KeyNotFoundException($"'{name}' is not a fixture in {PinsFileName}.");
    }

    private static Dictionary<string, FixturePin> ReadAll()
    {
        string pinsPath = RepositoryFiles.PathOf(PinsFileName);
        return JsonReport.Read<Dictionary<string, FixturePin>>(File.ReadAllText(pinsPath));
    }
}

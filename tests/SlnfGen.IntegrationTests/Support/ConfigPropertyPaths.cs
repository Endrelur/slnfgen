namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Re-expresses the property paths of a fixture for the configuration file the scenario writes. fixtures.json gives each path
/// relative to the solution folder, but the config format reads a path relative to the folder of the configuration file, so
/// each path is written relative to the workspace that holds the configuration.
/// </summary>
internal static class ConfigPropertyPaths
{
    /// <summary>
    /// Gets the property values of a fixture as the configuration file must state them.
    /// </summary>
    /// <param name="pin">The pin of the fixture, whose property values are relative to the solution folder.</param>
    /// <param name="solutionPath">The full path of the solution inside the fixture checkout.</param>
    /// <param name="workspaceFolder">The folder that holds the configuration file.</param>
    /// <returns>The property values, each a path relative to the workspace with a trailing separator.</returns>
    public static Dictionary<string, string> Of(FixturePin pin, string solutionPath, string workspaceFolder)
    {
        string solutionFolder = Path.GetDirectoryName(solutionPath)!;
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> property in pin.Properties)
        {
            values.Add(property.Key, ValueFromWorkspace(property.Value, solutionFolder, workspaceFolder));
        }

        return values;
    }

    private static string ValueFromWorkspace(string solutionRelativeValue, string solutionFolder, string workspaceFolder)
    {
        string folder = Path.GetFullPath(Path.Combine(solutionFolder, solutionRelativeValue));
        string fromWorkspace = Path.GetRelativePath(workspaceFolder, folder).Replace('\\', '/');
        return fromWorkspace.EndsWith('/') ? fromWorkspace : fromWorkspace + "/";
    }
}

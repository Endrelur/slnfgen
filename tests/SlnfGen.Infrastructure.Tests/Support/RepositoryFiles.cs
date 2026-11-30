namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Finds files in the repository from a test, so that tests can read committed artefacts such as the schema.
/// </summary>
internal static class RepositoryFiles
{
    private const string Marker = "global.json";

    /// <summary>
    /// Builds the full path of a file in the repository.
    /// </summary>
    /// <param name="segments">The path segments relative to the repository root.</param>
    /// <returns>The full path.</returns>
    public static string PathOf(params string[] segments)
    {
        return Path.Combine([Root, .. segments]);
    }

    private static string Root => FindRoot();

    private static string FindRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, Marker)))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new DirectoryNotFoundException($"{Marker} was not found above the test output.");
    }
}

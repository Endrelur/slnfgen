namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Finds the repository root from the folder the test assembly runs in, so that every path is found the same way on any machine.
/// </summary>
internal static class RepositoryLayout
{
    private const string SolutionRelativePath = "src/SlnfGen.slnx";

    /// <summary>
    /// Gets the full path of the repository root.
    /// </summary>
    public static string Root
    {
        get
        {
            string? root = FindRoot(AppContext.BaseDirectory);
            return root ?? throw new InvalidOperationException(
                $"No folder above {AppContext.BaseDirectory} contains {SolutionRelativePath}.");
        }
    }

    private static string? FindRoot(string startingDirectory)
    {
        string? directory = startingDirectory;
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory, SolutionRelativePath)))
            {
                return directory;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }
}

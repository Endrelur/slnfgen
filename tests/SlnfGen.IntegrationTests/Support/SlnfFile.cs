namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// A solution filter file as Visual Studio reads it: the solution it belongs to and the projects it lists.
/// </summary>
/// <param name="Solution">The solution section of the file.</param>
internal sealed record SlnfFile(SlnfSolution Solution)
{
    /// <summary>
    /// Reads a filter file from disk.
    /// </summary>
    /// <param name="path">The full path of the filter file.</param>
    /// <returns>The parsed filter file.</returns>
    public static SlnfFile Read(string path)
    {
        return JsonReport.Read<SlnfFile>(File.ReadAllText(path));
    }

    /// <summary>
    /// Resolves the solution path of the filter file to a full path, the way Visual Studio does: relative to the filter file.
    /// </summary>
    /// <param name="filterPath">The full path of the filter file.</param>
    /// <returns>The full path of the solution the filter points to.</returns>
    public string ResolveSolutionPath(string filterPath)
    {
        string filterFolder = Path.GetDirectoryName(filterPath) ?? string.Empty;
        return Path.GetFullPath(Path.Combine(filterFolder, Solution.Path.Replace('\\', '/')));
    }
}

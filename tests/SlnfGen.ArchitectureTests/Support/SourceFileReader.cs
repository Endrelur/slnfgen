namespace SlnfGen.ArchitectureTests.Support;

/// <summary>
/// Reads and parses the C# source files of a layer. Files under bin and obj folders are build output, so they are skipped.
/// </summary>
internal static class SourceFileReader
{
    private static readonly string[] BuildOutputFolders = ["bin", "obj"];

    /// <summary>
    /// Reads and parses every source file of the layer, in path order.
    /// </summary>
    /// <param name="layer">The layer whose sources to read.</param>
    /// <returns>The parsed files.</returns>
    public static IReadOnlyList<SourceFile> Of(LayerInfo layer)
    {
        return Directory.EnumerateFiles(layer.SourceDirectory, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(layer.SourceDirectory, path))
            .Where(relativePath => !IsBuildOutput(relativePath))
            .Order(StringComparer.Ordinal)
            .Select(relativePath => SourceFile.Read(layer, relativePath))
            .ToList();
    }

    private static bool IsBuildOutput(string relativePath)
    {
        string[] segments = relativePath.Split(Path.DirectorySeparatorChar);
        return segments.Any(segment => BuildOutputFolders.Contains(segment, StringComparer.Ordinal));
    }
}

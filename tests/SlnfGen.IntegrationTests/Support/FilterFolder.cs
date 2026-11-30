namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The folder that a configuration writes its filter files into. It reads the files as bytes and removes them, so that a run
/// can be compared with another run that writes the same files.
/// </summary>
/// <param name="path">The full path of the folder.</param>
internal sealed class FilterFolder(string path)
{
    private const string FilterSearchPattern = "*.slnf";

    /// <summary>
    /// Gets the full path of the folder.
    /// </summary>
    public string FullPath => path;

    /// <summary>
    /// Reads every filter file in the folder as bytes.
    /// </summary>
    /// <returns>The bytes of each file, keyed by file name.</returns>
    public Dictionary<string, byte[]> ReadFiles()
    {
        Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
        foreach (string filePath in Directory.GetFiles(path, FilterSearchPattern))
        {
            files.Add(System.IO.Path.GetFileName(filePath), File.ReadAllBytes(filePath));
        }

        return files;
    }

    /// <summary>
    /// Removes the folder and the filter files in it, if it exists.
    /// </summary>
    public void Delete()
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}

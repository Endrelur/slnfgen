namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Owns a unique folder for one integration test. Configuration files and generated filters are written here, never into a
/// fixture checkout, and the folder is removed when the test ends.
/// </summary>
internal sealed class TempWorkspace : IDisposable
{
    /// <summary>
    /// Creates an empty folder under the system temporary path.
    /// </summary>
    public TempWorkspace()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "slnfgen-integration", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    /// <summary>
    /// Gets the full path of the workspace folder.
    /// </summary>
    public string FullPath
    {
        get;
    }

    /// <summary>
    /// Removes the workspace folder and everything in it.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(FullPath))
        {
            Directory.Delete(FullPath, recursive: true);
        }
    }
}

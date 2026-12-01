namespace SlnfGen.Contracts.Files;

/// <summary>
/// A file that a use case or an adapter created for one step of a run. Disposing it removes the file if it still exists, so a
/// failed or cancelled step leaves no file behind.
/// </summary>
/// <param name="path">The full path of the file.</param>
/// <param name="deleteFile">Removes the file. Called once, when the object is disposed.</param>
public sealed class TemporaryFile(string path, Action deleteFile) : IDisposable
{
    private bool disposed;

    /// <summary>
    /// Gets the full path of the file.
    /// </summary>
    public string Path => path;

    /// <summary>
    /// Removes the file if it still exists. A second call does nothing.
    /// </summary>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        deleteFile();
    }
}

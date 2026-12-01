namespace SlnfGen.Contracts.Releases;

/// <summary>
/// An archive that a release feed downloaded, with the SHA-256 digest of the bytes that were written. The object owns the
/// file: disposing it removes the downloaded file, unless it was already removed.
/// </summary>
/// <param name="path">The full path of the downloaded file.</param>
/// <param name="sha256Hex">The SHA-256 digest of the file, in hexadecimal.</param>
/// <param name="removeFile">Removes the file. Called once, when the object is disposed.</param>
public sealed class DownloadedArchive(string path, string sha256Hex, Action removeFile) : IDisposable
{
    private bool disposed;

    /// <summary>
    /// Gets the full path of the downloaded file.
    /// </summary>
    public string Path => path;

    /// <summary>
    /// Gets the SHA-256 digest of the file, in hexadecimal.
    /// </summary>
    public string Sha256Hex => sha256Hex;

    /// <summary>
    /// Removes the downloaded file if it still exists. A second call does nothing.
    /// </summary>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        removeFile();
    }
}

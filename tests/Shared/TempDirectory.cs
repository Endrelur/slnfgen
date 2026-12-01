using System.Text;

namespace SlnfGen.TestSupport;

/// <summary>
/// Owns a unique folder for one test, so that each test works on real files and removes them when it ends. Every test
/// project links this file, so the folders are created and removed the same way everywhere.
/// </summary>
internal sealed class TempDirectory : IDisposable
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Creates an empty folder under the system temporary path.
    /// </summary>
    public TempDirectory()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "slnfgen-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(FullPath);
    }

    /// <summary>
    /// Gets the full path of the folder.
    /// </summary>
    public string FullPath
    {
        get;
    }

    /// <summary>
    /// Writes a text file as UTF-8 without a byte order mark, creating its folders when needed.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the folder.</param>
    /// <param name="content">The text to write.</param>
    /// <returns>The full path of the written file.</returns>
    public string WriteText(string relativePath, string content)
    {
        string fullPath = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content, Utf8WithoutBom);
        return fullPath;
    }

    /// <summary>
    /// Writes a text file that starts with a UTF-8 byte order mark, creating its folders when needed.
    /// </summary>
    /// <param name="relativePath">The path of the file, relative to the folder.</param>
    /// <param name="content">The text to write after the byte order mark.</param>
    /// <returns>The full path of the written file.</returns>
    public string WriteWithByteOrderMark(string relativePath, string content)
    {
        string fullPath = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        byte[] byteOrderMark = [0xEF, 0xBB, 0xBF];
        File.WriteAllBytes(fullPath, [.. byteOrderMark, .. Utf8WithoutBom.GetBytes(content)]);
        return fullPath;
    }

    /// <summary>
    /// Builds the full path of an entry inside the folder without creating it.
    /// </summary>
    /// <param name="relativePath">The path of the entry, relative to the folder.</param>
    /// <returns>The full path.</returns>
    public string PathOf(string relativePath)
    {
        return Path.Combine(FullPath, relativePath);
    }

    /// <summary>
    /// Deletes the folder and everything in it.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(FullPath))
        {
            Directory.Delete(FullPath, recursive: true);
        }
    }
}

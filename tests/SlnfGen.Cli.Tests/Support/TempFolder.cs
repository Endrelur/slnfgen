using System.Text;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Owns a unique folder for one test, so that end-to-end tests run on real files and remove them when they end.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    private static readonly UTF8Encoding Utf8WithoutBom = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Creates an empty folder under the system temporary path.
    /// </summary>
    public TempFolder()
    {
        FullPath = Path.Combine(Path.GetTempPath(), "slnfgen-cli-tests", Guid.NewGuid().ToString("N"));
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
        string fullPath = Path.Combine(FullPath, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        File.WriteAllText(fullPath, content, Utf8WithoutBom);
        return fullPath;
    }

    /// <summary>
    /// Removes the folder and everything in it.
    /// </summary>
    public void Dispose()
    {
        if (Directory.Exists(FullPath))
        {
            Directory.Delete(FullPath, recursive: true);
        }
    }
}

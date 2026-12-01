namespace SlnfGen.Contracts.FileSystem;

/// <summary>
/// Answers the file system questions that the setup and read-only commands need, so that they can be tested without
/// touching the disk.
/// </summary>
public interface IFileSystemProbe
{
    /// <summary>
    /// Checks whether a file exists.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>True when a file exists at the path.</returns>
    bool FileExists(string fullPath);

    /// <summary>
    /// Checks whether a folder exists.
    /// </summary>
    /// <param name="fullPath">The full path of the folder.</param>
    /// <returns>True when a folder exists at the path.</returns>
    bool DirectoryExists(string fullPath);

    /// <summary>
    /// Checks whether a file can be created in a folder that exists.
    /// </summary>
    /// <param name="directory">The full path of an existing folder.</param>
    /// <returns>True when the current user can create files there.</returns>
    bool CanWriteToDirectory(string directory);

    /// <summary>
    /// Lists the solution files that sit directly in a folder, without looking in subfolders.
    /// </summary>
    /// <param name="directory">The full path of the folder to search.</param>
    /// <returns>The full paths of the <c>.sln</c> and <c>.slnx</c> files, sorted.</returns>
    IReadOnlyList<string> FindSolutionFiles(string directory);
}

using SlnfGen.Contracts.FileSystem;

namespace SlnfGen.Infrastructure.FileSystem;

/// <summary>
/// Answers file system questions for the setup and read-only commands, using the real disk.
/// </summary>
internal sealed class FileSystemProbe : IFileSystemProbe
{
    /// <summary>
    /// Checks whether a file exists.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>True when a file exists at the path.</returns>
    public bool FileExists(string fullPath)
    {
        return File.Exists(fullPath);
    }

    /// <summary>
    /// Checks whether a folder exists.
    /// </summary>
    /// <param name="fullPath">The full path of the folder.</param>
    /// <returns>True when a folder exists at the path.</returns>
    public bool DirectoryExists(string fullPath)
    {
        return Directory.Exists(fullPath);
    }

    /// <summary>
    /// Checks whether a file can be created in a folder that exists.
    /// </summary>
    /// <param name="directory">The full path of an existing folder.</param>
    /// <returns>True when the current user can create files there.</returns>
    public bool CanWriteToDirectory(string directory)
    {
        return WritePermissionProbe.CanWriteTo(directory);
    }

    /// <summary>
    /// Lists the solution files that sit directly in a folder, without looking in subfolders.
    /// </summary>
    /// <param name="directory">The full path of the folder to search.</param>
    /// <returns>The full paths of the <c>.sln</c> and <c>.slnx</c> files, sorted.</returns>
    public IReadOnlyList<string> FindSolutionFiles(string directory)
    {
        return SolutionFileLister.ListIn(directory);
    }
}

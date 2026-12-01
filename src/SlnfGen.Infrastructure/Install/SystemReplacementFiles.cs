using System.Runtime.Versioning;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Performs the replacer's file operations on the file system.
/// </summary>
internal sealed class SystemReplacementFiles : IReplacementFiles
{
    /// <summary>
    /// Checks whether a file exists.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>True when the file exists.</returns>
    public bool Exists(string path)
    {
        return File.Exists(path);
    }

    /// <summary>
    /// Moves a file, replacing a file that already has the destination path. On one file system this is a rename.
    /// </summary>
    /// <param name="source">The file to move.</param>
    /// <param name="destination">The new path.</param>
    public void Move(string source, string destination)
    {
        File.Move(source, destination, overwrite: true);
    }

    /// <summary>
    /// Deletes a file.
    /// </summary>
    /// <param name="path">The file.</param>
    public void Delete(string path)
    {
        File.Delete(path);
    }

    /// <summary>
    /// Gives the destination the permissions of the source, with the owner's execute bit set. Only POSIX systems have modes.
    /// </summary>
    /// <param name="source">The file whose permissions are copied.</param>
    /// <param name="destination">The file that receives them.</param>
    [UnsupportedOSPlatform("windows")]
    public void CopyPermissions(string source, string destination)
    {
        UnixFileMode mode = File.GetUnixFileMode(source) | UnixFileMode.UserExecute;
        File.SetUnixFileMode(destination, mode);
    }
}

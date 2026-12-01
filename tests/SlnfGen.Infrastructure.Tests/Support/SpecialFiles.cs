using System.Diagnostics;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Creates the special entries that the file guard must refuse: symbolic links to devices, named pipes, and sparse files
/// of a given size, so that a size limit can be tested without writing the bytes.
/// </summary>
internal static class SpecialFiles
{
    /// <summary>
    /// Creates a symbolic link at a path that points at a target.
    /// </summary>
    /// <param name="linkPath">The path of the link to create.</param>
    /// <param name="targetPath">The path the link points at.</param>
    public static void CreateSymlink(string linkPath, string targetPath)
    {
        File.CreateSymbolicLink(linkPath, targetPath);
    }

    /// <summary>
    /// Creates a named pipe with the mkfifo command.
    /// </summary>
    /// <param name="path">The path of the pipe to create.</param>
    public static void CreateFifo(string path)
    {
        ProcessStartInfo startInfo = new("mkfifo")
        {
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(path);
        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("mkfifo did not start.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"mkfifo failed for '{path}' with exit code {process.ExitCode}.");
        }
    }

    /// <summary>
    /// Creates a file of a given length without writing its bytes, where the file system supports sparse files.
    /// </summary>
    /// <param name="path">The path of the file to create.</param>
    /// <param name="length">The length of the file in bytes.</param>
    public static void CreateSparseFile(string path, long length)
    {
        using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write);
        stream.SetLength(length);
    }
}

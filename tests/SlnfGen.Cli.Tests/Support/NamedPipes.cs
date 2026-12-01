using System.Diagnostics;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Creates named pipes for the tests that check a path which is not a regular file. A pipe is made with mkfifo, so it
/// exists on Linux only.
/// </summary>
internal static class NamedPipes
{
    /// <summary>
    /// Creates a named pipe at a path with the mkfifo command.
    /// </summary>
    /// <param name="path">The path of the pipe to create.</param>
    public static void Create(string path)
    {
        ProcessStartInfo startInfo = new("mkfifo")
        {
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(path);
        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("mkfifo did not start.");
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"mkfifo failed for '{path}' with exit code {process.ExitCode}.");
        }
    }
}

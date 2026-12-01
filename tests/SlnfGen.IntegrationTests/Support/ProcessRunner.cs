using System.Diagnostics;
using System.Text;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Starts a program as a child process, reads both of its output streams to the end, and stops it when it runs too long.
/// </summary>
internal static class ProcessRunner
{
    private static readonly TimeSpan MaximumRunTime = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Runs a program with the given arguments and returns what it printed and how it exited.
    /// </summary>
    /// <param name="fileName">The program to start.</param>
    /// <param name="arguments">The arguments, passed one by one so that no shell splits them.</param>
    /// <returns>The result of the run.</returns>
    public static CliRun Run(string fileName, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo startInfo = new()
        {
            FileName = fileName,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using Process process = new()
        {
            StartInfo = startInfo,
        };
        var standardError = new StringBuilder();
        process.ErrorDataReceived += (_, line) => AppendLine(standardError, line.Data);

        DateTime startedAt = DateTime.UtcNow;
        process.Start();
        process.BeginErrorReadLine();
        string standardOutput = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(MaximumRunTime))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException($"'{fileName}' did not exit within {MaximumRunTime}.");
        }

        process.WaitForExit();
        return new CliRun(
            ExitCode: process.ExitCode,
            StandardOutput: standardOutput,
            StandardError: standardError.ToString(),
            Elapsed: DateTime.UtcNow - startedAt);
    }

    private static void AppendLine(StringBuilder builder, string? line)
    {
        if (line is not null)
        {
            builder.AppendLine(line);
        }
    }
}

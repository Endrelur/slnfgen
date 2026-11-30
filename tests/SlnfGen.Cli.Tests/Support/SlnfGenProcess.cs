using Shouldly;
using System.Diagnostics;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Launches the built slnfgen assembly in a separate process, through the dotnet host, so that a test runs the real Main
/// with the real console streams and the real exit code.
/// </summary>
internal static class SlnfGenProcess
{
    private const string AssemblyFileName = "slnfgen.dll";
    private const string HostEnvironmentVariable = "DOTNET_HOST_PATH";
    private const string HostFallbackCommand = "dotnet";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Gets the full path of the built slnfgen assembly, which the test output holds because the test project references the
    /// Cli project.
    /// </summary>
    public static string AssemblyPath => Path.Combine(AppContext.BaseDirectory, AssemblyFileName);

    /// <summary>
    /// Runs slnfgen with the arguments in the given working directory, and waits for it to exit.
    /// </summary>
    /// <param name="workingDirectory">The folder the process starts in.</param>
    /// <param name="arguments">The command line arguments, one per element.</param>
    /// <returns>The exit code and the text of each stream.</returns>
    public static async Task<ProcessOutcome> RunAsync(string workingDirectory, params string[] arguments)
    {
        File.Exists(AssemblyPath).ShouldBeTrue(
            $"The built slnfgen assembly was not found at {AssemblyPath}. Build SlnfGen.Cli before running the tests.");

        using Process process = Start(workingDirectory, arguments);
        Task<string> standardOutput = process.StandardOutput.ReadToEndAsync();
        Task<string> standardError = process.StandardError.ReadToEndAsync();
        using var cancellation = new CancellationTokenSource(Timeout);
        await process.WaitForExitAsync(cancellation.Token).ConfigureAwait(false);
        string outputText = await standardOutput.ConfigureAwait(false);
        string errorText = await standardError.ConfigureAwait(false);
        return new ProcessOutcome(process.ExitCode, outputText, errorText);
    }

    private static Process Start(string workingDirectory, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(HostCommand())
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        startInfo.ArgumentList.Add(AssemblyPath);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return Process.Start(startInfo) ?? throw new InvalidOperationException("The dotnet host did not start.");
    }

    private static string HostCommand()
    {
        return Environment.GetEnvironmentVariable(HostEnvironmentVariable) is { Length: > 0 } hostPath
            ? hostPath
            : HostFallbackCommand;
    }
}

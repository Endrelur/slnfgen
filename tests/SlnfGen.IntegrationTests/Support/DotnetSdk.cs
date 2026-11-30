using System.ComponentModel;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Runs the dotnet SDK that the tests run under, for checks that need the SDK itself, such as dotnet sln.
/// </summary>
internal static class DotnetSdk
{
    private const string HostPathVariable = "DOTNET_HOST_PATH";
    private const string DefaultHost = "dotnet";
    private const string SlnListSeparatorPrefix = "---";

    private static bool? available;

    /// <summary>
    /// Gets the dotnet executable: the one that started the tests when the runner set it, otherwise dotnet on the PATH.
    /// </summary>
    public static string HostPath => Environment.GetEnvironmentVariable(HostPathVariable) is { Length: > 0 } hostPath
        ? hostPath
        : DefaultHost;

    /// <summary>
    /// Reports whether dotnet can be started and reports a version, which decides whether SDK checks can run.
    /// </summary>
    /// <returns>True when dotnet --version exits with zero.</returns>
    public static bool IsAvailable()
    {
        available ??= ProbeVersion();
        return available.Value;
    }

    /// <summary>
    /// Runs a dotnet command with the given arguments.
    /// </summary>
    /// <param name="arguments">The command and its options, passed one by one.</param>
    /// <returns>The result of the run.</returns>
    public static CliRun Run(IReadOnlyList<string> arguments)
    {
        return ProcessRunner.Run(HostPath, arguments);
    }

    /// <summary>
    /// Counts the projects that dotnet sln list prints, which are the non-empty lines after its dashed separator.
    /// </summary>
    /// <param name="slnListOutput">The standard output of dotnet sln list.</param>
    /// <returns>The number of listed projects.</returns>
    public static int CountListedProjects(string slnListOutput)
    {
        return slnListOutput.Split('\n')
            .SkipWhile(line => !line.TrimStart().StartsWith(SlnListSeparatorPrefix, StringComparison.Ordinal))
            .Skip(1)
            .Count(line => !string.IsNullOrWhiteSpace(line));
    }

    private static bool ProbeVersion()
    {
        try
        {
            return Run(["--version"]).ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}

using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;

namespace SlnfGen.Infrastructure.Environment;

/// <summary>
/// Answers what the machine offers: the runtime, whether the dotnet SDK can be found and whether output is an
/// interactive terminal. It finds the SDK by looking for its executable, so it never starts a process.
/// </summary>
internal sealed class EnvironmentProbe(
    IHostFacts host,
    IEnvironmentVariables variables,
    IFileSystemProbe fileSystem) : IEnvironmentProbe
{
    private const string PathVariable = "PATH";
    private const string DotnetRootVariable = "DOTNET_ROOT";
    private const string CiVariable = "CI";
    private const string DotnetExecutable = "dotnet";
    private const string DotnetWindowsExecutable = "dotnet.exe";

    /// <summary>
    /// Gets a description of the .NET runtime that runs the tool.
    /// </summary>
    public string RuntimeDescription => host.RuntimeDescription;

    /// <summary>
    /// Gets a value that is true when standard output is a terminal and the CI variable is not set.
    /// </summary>
    public bool IsInteractiveTerminal => !host.IsOutputRedirected && string.IsNullOrEmpty(variables.Get(CiVariable));

    /// <summary>
    /// Checks whether the dotnet SDK can be found on this machine, either on the PATH or under DOTNET_ROOT.
    /// </summary>
    /// <returns>True when a dotnet executable exists in one of those folders.</returns>
    public bool IsDotnetSdkAvailable()
    {
        return ExecutableOnPath() || ExecutableUnderDotnetRoot();
    }

    private bool ExecutableOnPath()
    {
        string? pathValue = variables.Get(PathVariable);
        if (string.IsNullOrEmpty(pathValue))
        {
            return false;
        }

        foreach (string directory in pathValue.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            if (ExecutableIn(directory))
            {
                return true;
            }
        }

        return false;
    }

    private bool ExecutableUnderDotnetRoot()
    {
        string? dotnetRoot = variables.Get(DotnetRootVariable);
        return !string.IsNullOrEmpty(dotnetRoot) && ExecutableIn(dotnetRoot);
    }

    private bool ExecutableIn(string directory)
    {
        return fileSystem.FileExists(Path.Combine(directory, DotnetExecutable))
            || fileSystem.FileExists(Path.Combine(directory, DotnetWindowsExecutable));
    }
}

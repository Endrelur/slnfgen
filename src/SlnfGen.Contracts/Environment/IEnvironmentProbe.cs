namespace SlnfGen.Contracts.Environment;

/// <summary>
/// Describes the machine and terminal that doctor reports on, so that environment checks can be tested without a real
/// runtime.
/// </summary>
public interface IEnvironmentProbe
{
    /// <summary>
    /// Gets a description of the .NET runtime that runs the tool, such as its framework version.
    /// </summary>
    string RuntimeDescription
    {
        get;
    }

    /// <summary>
    /// Checks whether the dotnet SDK can be found on this machine.
    /// </summary>
    /// <returns>True when the SDK is installed and reachable.</returns>
    bool IsDotnetSdkAvailable();

    /// <summary>
    /// Gets a value that is true when standard output is an interactive terminal, so that animations can be shown.
    /// </summary>
    bool IsInteractiveTerminal
    {
        get;
    }
}

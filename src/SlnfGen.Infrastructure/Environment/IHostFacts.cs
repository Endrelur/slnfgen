namespace SlnfGen.Infrastructure.Environment;

/// <summary>
/// Describes the process that runs the tool, so that the environment probe does not read process-wide state directly.
/// </summary>
internal interface IHostFacts
{
    /// <summary>
    /// Gets a description of the .NET runtime that runs the tool.
    /// </summary>
    string RuntimeDescription
    {
        get;
    }

    /// <summary>
    /// Gets a value that is true when standard output is redirected to a file or a pipe.
    /// </summary>
    bool IsOutputRedirected
    {
        get;
    }
}

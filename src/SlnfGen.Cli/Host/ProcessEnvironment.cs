namespace SlnfGen.Cli.Host;

/// <summary>
/// Reads the working directory, processor count and environment variables of the running process.
/// </summary>
internal sealed class ProcessEnvironment : ICliEnvironment
{
    /// <summary>
    /// Gets the current directory of the process.
    /// </summary>
    public string WorkingDirectory => Directory.GetCurrentDirectory();

    /// <summary>
    /// Gets the number of logical processors of the machine.
    /// </summary>
    public int ProcessorCount => Environment.ProcessorCount;

    /// <summary>
    /// Reads an environment variable of the running process.
    /// </summary>
    /// <param name="name">The name of the variable.</param>
    /// <returns>The value, or null when the variable is not set.</returns>
    public string? GetVariable(string name)
    {
        return Environment.GetEnvironmentVariable(name);
    }
}

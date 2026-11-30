namespace SlnfGen.Cli.Host;

/// <summary>
/// Supplies the facts about the process and the machine that commands read, so that tests can state them instead of
/// depending on the machine they run on.
/// </summary>
internal interface ICliEnvironment
{
    /// <summary>
    /// Gets the folder that relative paths and the default configuration file start from.
    /// </summary>
    string WorkingDirectory
    {
        get;
    }

    /// <summary>
    /// Gets the number of processors, which the parallel flag uses when it is given without a number.
    /// </summary>
    int ProcessorCount
    {
        get;
    }

    /// <summary>
    /// Reads an environment variable.
    /// </summary>
    /// <param name="name">The name of the variable.</param>
    /// <returns>The value, or null when the variable is not set.</returns>
    string? GetVariable(string name);
}

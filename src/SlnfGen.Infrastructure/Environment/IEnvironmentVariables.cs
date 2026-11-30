namespace SlnfGen.Infrastructure.Environment;

/// <summary>
/// Reads environment variables, so that the probe can be given a fixed set of them in tests.
/// </summary>
internal interface IEnvironmentVariables
{
    /// <summary>
    /// Reads the value of a variable.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or null when the variable is not set.</returns>
    string? Get(string name);
}

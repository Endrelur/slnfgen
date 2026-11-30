namespace SlnfGen.Infrastructure.Environment;

/// <summary>
/// Reads variables from the real process environment.
/// </summary>
internal sealed class SystemEnvironmentVariables : IEnvironmentVariables
{
    /// <summary>
    /// Reads the value of a variable from the process environment.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or null when the variable is not set.</returns>
    public string? Get(string name)
    {
        return System.Environment.GetEnvironmentVariable(name);
    }
}

using SlnfGen.Cli.Host;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Supplies the environment facts a command reads, set by each test, so that no test depends on the machine it runs on.
/// </summary>
internal sealed class FakeCliEnvironment : ICliEnvironment
{
    private readonly Dictionary<string, string> variables = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets or sets the folder that relative paths start from.
    /// </summary>
    public string WorkingDirectory { get; set; } = Path.Combine(Path.DirectorySeparatorChar.ToString(), "work");

    /// <summary>
    /// Gets or sets the number of processors that the flag without a value uses.
    /// </summary>
    public int ProcessorCount { get; set; } = 8;

    /// <summary>
    /// Sets an environment variable for the test.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <param name="value">The value. An empty value behaves like an unset variable.</param>
    public void SetVariable(string name, string value)
    {
        variables[name] = value;
    }

    /// <summary>
    /// Reads an environment variable that the test set.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or null when the test did not set it.</returns>
    public string? GetVariable(string name)
    {
        return variables.TryGetValue(name, out string? value) ? value : null;
    }
}

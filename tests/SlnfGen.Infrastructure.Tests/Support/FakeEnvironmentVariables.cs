using SlnfGen.Infrastructure.Environment;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Stands in for the process environment with a fixed set of variables, so that PATH and CI lookups are predictable.
/// </summary>
internal sealed class FakeEnvironmentVariables(params (string Name, string Value)[] variables) : IEnvironmentVariables
{
    private readonly Dictionary<string, string> values =
        variables.ToDictionary(variable => variable.Name, variable => variable.Value, StringComparer.Ordinal);

    /// <summary>
    /// Gets the value of a variable.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>The value, or null when the variable is not set.</returns>
    public string? Get(string name)
    {
        return values.TryGetValue(name, out string? value) ? value : null;
    }
}

using SlnfGen.Contracts.Init;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The JSON document of an init run.
/// </summary>
/// <param name="ConfigPath">The configuration file that was created.</param>
/// <param name="SolutionPath">The solution that the configuration points at.</param>
internal sealed record InitJsonDocument(string ConfigPath, string SolutionPath)
{
    /// <summary>
    /// Converts an init result to its JSON document.
    /// </summary>
    /// <param name="result">The result to convert.</param>
    /// <returns>The JSON document.</returns>
    public static InitJsonDocument From(InitResult result)
    {
        return new InitJsonDocument(ConfigPath: result.ConfigPath, SolutionPath: result.SolutionPath);
    }
}

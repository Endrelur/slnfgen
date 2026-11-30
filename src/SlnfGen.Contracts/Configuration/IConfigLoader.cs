using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Configuration;

/// <summary>
/// Reads and validates the configuration file, so that generation starts from a complete and checked model.
/// </summary>
public interface IConfigLoader
{
    /// <summary>
    /// Loads the configuration file at a path.
    /// </summary>
    /// <param name="configPath">The path of the configuration file.</param>
    /// <returns>The validated configuration, or a failure that names the problem and its location.</returns>
    Result<SlnfGenConfig> Load(string configPath);
}

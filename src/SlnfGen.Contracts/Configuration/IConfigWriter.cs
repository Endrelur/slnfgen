using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Configuration;

/// <summary>
/// Writes a new configuration file, so that the setup command can create one that the loader will accept.
/// </summary>
public interface IConfigWriter
{
    /// <summary>
    /// Writes a configuration file that does not exist yet.
    /// </summary>
    /// <param name="configPath">The full path of the configuration file to create.</param>
    /// <param name="config">The configuration to serialise.</param>
    /// <param name="includeSchemaReference">True to add the schema reference that editors use for completion.</param>
    /// <returns>Success, or a failure when the file cannot be written.</returns>
    Result Write(string configPath, SlnfGenConfig config, bool includeSchemaReference);
}

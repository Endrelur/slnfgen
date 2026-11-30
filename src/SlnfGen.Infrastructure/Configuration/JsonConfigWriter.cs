using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.Text.Json;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Writes a new configuration file as indented UTF-8 with LF line endings. It never replaces an existing file, so a
/// setup command cannot lose a user's configuration.
/// </summary>
internal sealed class JsonConfigWriter : IConfigWriter
{
    private const string ConfigDescription = "Config file";
    private const string SchemaReference =
        "https://raw.githubusercontent.com/Endrelur/slnfgen/main/schema/slnfgen.schema.json";

    /// <summary>
    /// Writes a configuration file that does not exist yet.
    /// </summary>
    /// <param name="configPath">The full path of the configuration file to create. Missing folders are created.</param>
    /// <param name="config">The configuration to serialise.</param>
    /// <param name="includeSchemaReference">True to add the schema reference as the first property.</param>
    /// <returns>Success, or a failure when the file exists or cannot be written.</returns>
    public Result Write(string configPath, SlnfGenConfig config, bool includeSchemaReference)
    {
        BoundaryFailure pathFailure = new(ErrorCode.InvalidArgument, configPath, ConfigDescription);
        Result<string> fullPath = BoundaryGuard.Run(pathFailure, () => Path.GetFullPath(configPath));
        return fullPath.Match(
            onSuccess: path => NewConfigFileWriter.Write(path, Serialise(config, includeSchemaReference)),
            onFailure: Result.Failure);
    }

    private static string Serialise(SlnfGenConfig config, bool includeSchemaReference)
    {
        string? schemaReference = includeSchemaReference ? SchemaReference : null;
        ConfigDocument document = ConfigDocumentFactory.From(config, schemaReference);
        string json = JsonSerializer.Serialize(document, ConfigJsonContext.Default.ConfigDocument);
        return json + "\n";
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Holds the JSON serialisation rules for the configuration file. The source generated metadata is what the schema
/// exporter reads, so the rules are declared once here.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true,
    IndentSize = 2,
    NewLine = "\n")]
[JsonSerializable(typeof(ConfigDocument))]
internal sealed partial class ConfigJsonContext : JsonSerializerContext
{
}

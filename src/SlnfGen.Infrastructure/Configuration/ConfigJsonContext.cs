using System.Diagnostics.CodeAnalysis;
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
    AllowDuplicateProperties = false,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true,
    IndentSize = 2,
    NewLine = "\n")]
[JsonSerializable(typeof(ConfigDocument))]
[SuppressMessage(
    "Microsoft.Maintainability",
    "CA1506:AvoidExcessiveClassCoupling",
    Justification = "The coupling comes from System.Text.Json source generation over the configuration DTO types. "
        + "The generator emits the metadata for every type in the graph, so the count cannot be reduced by hand.")]
internal sealed partial class ConfigJsonContext : JsonSerializerContext
{
}

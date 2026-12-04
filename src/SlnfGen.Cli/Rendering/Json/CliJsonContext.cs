using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// The source-generated JSON serialiser for every document the command line writes, so that the output is indented,
/// camel case and needs no run-time reflection.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GenerateJsonDocument))]
[JsonSerializable(typeof(DoctorJsonDocument))]
[JsonSerializable(typeof(UpdateJsonDocument))]
[JsonSerializable(typeof(InitJsonDocument))]
[JsonSerializable(typeof(ErrorDocument))]
[JsonSerializable(typeof(EvidenceJson))]
[SuppressMessage(
    "Microsoft.Maintainability",
    "CA1506:AvoidExcessiveClassCoupling",
    Justification = "The coupling comes from System.Text.Json source generation over the JSON document types. "
        + "The generator emits the metadata for every type in the graph, so the count cannot be reduced by hand.")]
internal sealed partial class CliJsonContext : JsonSerializerContext
{
}

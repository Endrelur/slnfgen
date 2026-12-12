using System.Text.Json;
using System.Text.Json.Serialization;

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The configuration file the integration tests write, in the shape the config format spec defines.
/// </summary>
/// <param name="Solution">The solution, relative to the configuration file.</param>
/// <param name="Properties">The property values, or null when the configuration sets none.</param>
/// <param name="Filters">The filters to generate.</param>
/// <param name="FollowImports">The followImports switch, or null to leave it out and take the default.</param>
internal sealed record ConfigFile(
    string Solution,
    IReadOnlyDictionary<string, string>? Properties,
    IReadOnlyList<FilterSpec> Filters,
    bool? FollowImports = null)
{
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>
    /// Writes the configuration to a file as UTF-8 JSON.
    /// </summary>
    /// <param name="path">The full path of the configuration file.</param>
    public void WriteTo(string path)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(this, WriteOptions));
    }
}

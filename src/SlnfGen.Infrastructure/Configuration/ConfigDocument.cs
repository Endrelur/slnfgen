using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Describes the top level of the configuration file, so that reading, writing and the published schema share one
/// definition of the format.
/// </summary>
[Description("Configuration for slnfgen: which projects each solution filter lists.")]
internal sealed class ConfigDocument
{
    /// <summary>
    /// Gets the schema reference that editors use for completion. It is read and ignored when the file is loaded.
    /// </summary>
    [JsonPropertyName("$schema")]
    [Description("Schema reference that editors use for completion. The tool ignores it.")]
    public string? Schema
    {
        get; init;
    }

    /// <summary>
    /// Gets the solution that filters use unless they name their own. Relative to the folder of this file.
    /// </summary>
    [Description("The .sln or .slnx file that filters use unless a filter names its own. Relative to this file.")]
    public string? Solution
    {
        get; init;
    }

    /// <summary>
    /// Gets the MSBuild-style property values used to resolve references such as $(RepoRoot).
    /// </summary>
    [Description("Property values used to resolve $(Name) in ProjectReference paths.")]
    public Dictionary<string, string>? Properties
    {
        get; init;
    }

    /// <summary>
    /// Gets whether project references in imported files are followed. Absent means false.
    /// </summary>
    [Description("Follow ProjectReference items that come from imported files such as Directory.Build.targets and "
        + "explicit Import elements. Default true. false reports those references as GEN005 and does not follow them.")]
    public bool? FollowImports
    {
        get; init;
    }

    /// <summary>
    /// Gets the operating systems whose conditions are evaluated. Absent means all three.
    /// </summary>
    [Description("The operating systems whose conditions are evaluated: windows, linux and osx. Absent means all three. "
        + "Each named system is one evaluation, and an edge that only some of them add is reported as GEN010.")]
    public List<string?>? OperatingSystems
    {
        get; init;
    }

    /// <summary>
    /// Gets whether the SDKs pinned in global.json are read from the NuGet package folder. Absent means they are not.
    /// </summary>
    [JsonPropertyName("msbuildSdks")]
    [Description("Reading of the SDKs that global.json msbuild-sdks pins, from the NuGet package folder. Absent means off.")]
    public ConfigMSBuildSdksDocument? MSBuildSdks
    {
        get; init;
    }

    /// <summary>
    /// Gets the filters to generate, in the order they are written.
    /// </summary>
    [JsonRequired]
    [Description("The filters to generate. At least one is required.")]
    public List<ConfigFilterDocument> Filters { get; init; } = [];
}

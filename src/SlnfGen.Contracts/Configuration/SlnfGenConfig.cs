using SlnfGen.Domain.Filters;

namespace SlnfGen.Contracts.Configuration;

/// <summary>
/// The configuration file after it has been loaded and validated, with every relative path still relative to the
/// configuration directory.
/// </summary>
/// <param name="ConfigDirectory">The folder that holds the configuration file. Relative paths resolve
/// against it.</param>
/// <param name="Solution">The default solution path for filters that do not name their own.</param>
/// <param name="Properties">MSBuild-style property values used to resolve references such as <c>$(Name)</c>.</param>
/// <param name="Filters">The filters to generate, in the order they were written.</param>
/// <param name="FollowImports">Whether project references in imported files are followed. True by default; false keeps the
/// 0.1.x graph and reports the imported references as GEN005.</param>
public sealed record SlnfGenConfig(
    string ConfigDirectory,
    string Solution,
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlyList<FilterSpec> Filters,
    bool FollowImports = true);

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
/// <param name="OperatingSystems">The operating systems to evaluate, as windows, linux and osx, in the order given; null evaluates all three.</param>
/// <param name="MSBuildSdks">Whether the SDKs pinned in global.json msbuild-sdks are read from the NuGet package folder; null when the
/// configuration does not say, which does not read them.</param>
public sealed record SlnfGenConfig(
    string ConfigDirectory,
    string Solution,
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlyList<FilterSpec> Filters,
    bool FollowImports = true,
    IReadOnlyList<string>? OperatingSystems = null,
    MSBuildSdksOption? MSBuildSdks = null)
{
    /// <summary>
    /// The prefix of the property names that slnfgen keeps for itself; the configuration may not set a property whose name starts
    /// with it, compared ignoring case, with a dot or a colon after it.
    /// </summary>
    public const string ReservedPropertyPrefix = "SlnfGen";

    /// <summary>
    /// The internal property that carries the package folder of the msbuildSdks option into project evaluation, when the option reads
    /// SDKs. It is added to the resolved properties only, never to the configuration file; the colon makes it a name that no project file can write.
    /// </summary>
    public const string MSBuildSdksFolderProperty = "SlnfGen:MSBuildSdks.PackageFolder";

    /// <summary>
    /// The internal property that carries the operating systems into project evaluation, separated by semicolons. It is added to the
    /// resolved properties only, never to the configuration file; the colon makes it a name that no project file can write.
    /// </summary>
    public const string OperatingSystemsProperty = "SlnfGen:OperatingSystems";
}

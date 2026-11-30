using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Describes one include or exclude entry: the project pattern and whether its dependencies come with it.
/// </summary>
[Description("A project pattern in include or exclude.")]
internal sealed class ConfigRuleDocument
{
    /// <summary>
    /// Gets the project name, or a path or glob that matches project paths.
    /// </summary>
    [JsonRequired]
    [Description("Project name, such as MyApp.Api, or a path or glob such as src/Shared/**.")]
    public string? Project
    {
        get; init;
    }

    /// <summary>
    /// Gets whether the matched projects bring their transitive dependencies with them.
    /// </summary>
    [Description("When true, the transitive project references of the matched projects are included too.")]
    public bool WithDependencies
    {
        get; init;
    }
}

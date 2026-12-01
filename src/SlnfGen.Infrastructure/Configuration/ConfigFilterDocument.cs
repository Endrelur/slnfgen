using System.ComponentModel;
using System.Text.Json.Serialization;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Describes one filter of the configuration file: its name, where its solution and output are, and its rules.
/// </summary>
[Description("One solution filter that slnfgen generates.")]
internal sealed class ConfigFilterDocument
{
    /// <summary>
    /// Gets the name that identifies the filter in messages and gives the default file name.
    /// </summary>
    [JsonRequired]
    [Description("Unique name of the filter, compared ignoring case. Also the default file name.")]
    public string? Name
    {
        get; init;
    }

    /// <summary>
    /// Gets the solution that this filter uses instead of the top-level solution.
    /// </summary>
    [Description("Solution for this filter only. Overrides the top-level solution.")]
    public string? Solution
    {
        get; init;
    }

    /// <summary>
    /// Gets where the filter file is written.
    /// </summary>
    [Description("Where the generated .slnf file is written.")]
    public ConfigOutputDocument? Output
    {
        get; init;
    }

    /// <summary>
    /// Gets the rules that select the starting projects. When empty, every project in the solution starts the filter.
    /// </summary>
    [Description("Projects that start the filter. When empty, every project in the solution is included.")]
    public List<ConfigRuleDocument>? Include
    {
        get; init;
    }

    /// <summary>
    /// Gets the rules that remove projects from the filter. Exclusion always wins over inclusion.
    /// </summary>
    [Description("Projects removed from the filter. Exclusion always wins over inclusion.")]
    public List<ConfigRuleDocument>? Exclude
    {
        get; init;
    }
}

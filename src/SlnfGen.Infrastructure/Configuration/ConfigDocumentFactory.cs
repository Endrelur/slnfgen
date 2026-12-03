using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Maps the typed configuration to the file shape. Empty optional parts are left out so the file stays short.
/// </summary>
internal static class ConfigDocumentFactory
{
    /// <summary>
    /// Creates the file shape for a configuration.
    /// </summary>
    /// <param name="config">The configuration to describe.</param>
    /// <param name="schemaReference">The schema URL to write, or null to write no schema reference.</param>
    /// <returns>The document, ready to serialise.</returns>
    public static ConfigDocument From(SlnfGenConfig config, string? schemaReference)
    {
        return new ConfigDocument
        {
            Schema = schemaReference,
            Solution = NullIfEmpty(config.Solution),
            Properties = new Dictionary<string, string>(config.Properties, StringComparer.Ordinal),
            FollowImports = config.FollowImports ? null : false,
            OperatingSystems = config.OperatingSystems is null ? null : [.. config.OperatingSystems],
            MSBuildSdks = MSBuildSdksFrom(config.MSBuildSdks),
            Filters = config.Filters.Select(FilterFrom).ToList(),
        };
    }

    private static ConfigMSBuildSdksDocument? MSBuildSdksFrom(MSBuildSdksOption? option)
    {
        if (option is null)
        {
            return null;
        }

        return new ConfigMSBuildSdksDocument
        {
            Read = option.Read,
            PackageFolder = option.PackageFolder,
        };
    }

    private static ConfigFilterDocument FilterFrom(FilterSpec filter)
    {
        return new ConfigFilterDocument
        {
            Name = filter.Name,
            Solution = filter.Solution,
            Output = OutputFrom(filter.Output),
            Include = filter.Include.Select(RuleFrom).ToList(),
            Exclude = filter.Exclude.Select(RuleFrom).ToList(),
        };
    }

    private static ConfigOutputDocument? OutputFrom(OutputSpec output)
    {
        if (output.Directory is null && output.FileName is null)
        {
            return null;
        }

        return new ConfigOutputDocument
        {
            Directory = output.Directory,
            FileName = output.FileName,
        };
    }

    private static ConfigRuleDocument RuleFrom(SelectionRule rule)
    {
        return new ConfigRuleDocument
        {
            Project = rule.Pattern,
            WithDependencies = rule.WithDependencies,
        };
    }

    private static string? NullIfEmpty(string value)
    {
        return value.Length == 0 ? null : value;
    }
}

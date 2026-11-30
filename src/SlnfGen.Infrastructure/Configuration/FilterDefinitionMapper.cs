using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Turns one filter of the configuration file into a filter definition, applying the defaults and the per-filter rules.
/// </summary>
internal static class FilterDefinitionMapper
{
    private const string SlnfExtension = ".slnf";
    private static readonly char[] PathSeparators = ['/', '\\'];

    /// <summary>
    /// Maps one filter, checking its name, output file name and rules.
    /// </summary>
    /// <param name="document">The filter as read from the file.</param>
    /// <param name="index">The position of the filter in the file, used to name a filter that has no name.</param>
    /// <param name="configPath">The configuration file, reported in failures.</param>
    /// <returns>The filter definition, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names the filter.</returns>
    public static Result<FilterSpec> Map(ConfigFilterDocument document, int index, string configPath)
    {
        return NameOf(document, index, configPath).Bind(name =>
            OutputOf(document.Output, name, configPath).Bind(output =>
                RulesOf(document.Include, "include", name, configPath).Bind(include =>
                    RulesOf(document.Exclude, "exclude", name, configPath).Map(exclude => new FilterSpec(
                        Name: name,
                        Solution: NullIfBlank(document.Solution),
                        Output: output,
                        Include: include,
                        Exclude: exclude)))));
    }

    private static Result<string> NameOf(ConfigFilterDocument document, int index, string configPath)
    {
        if (string.IsNullOrWhiteSpace(document.Name))
        {
            return ConfigErrors.Invalid<string>(
                $"The filter at filters[{index}] has a blank 'name'. Give every filter a unique name.",
                configPath);
        }

        return Result.Success(document.Name.Trim());
    }

    private static Result<OutputSpec> OutputOf(ConfigOutputDocument? output, string filterName, string configPath)
    {
        string? directory = NullIfBlank(output?.Directory);
        string? fileName = NullIfBlank(output?.FileName);
        if (fileName is null)
        {
            return Result.Success(new OutputSpec(Directory: directory, FileName: null));
        }

        return FileNameOf(fileName, filterName, configPath).Map(validFileName =>
            new OutputSpec(Directory: directory, FileName: validFileName));
    }

    private static Result<string> FileNameOf(string fileName, string filterName, string configPath)
    {
        if (fileName.IndexOfAny(PathSeparators) >= 0)
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{filterName}' has output.fileName '{fileName}' with a path separator. "
                + "Put the folder in output.directory instead.",
                configPath);
        }

        if (!fileName.EndsWith(SlnfExtension, StringComparison.OrdinalIgnoreCase))
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{filterName}' has output.fileName '{fileName}' that does not end in {SlnfExtension}.",
                configPath);
        }

        return Result.Success(fileName);
    }

    private static Result<IReadOnlyList<SelectionRule>> RulesOf(
        List<ConfigRuleDocument>? documents,
        string listName,
        string filterName,
        string configPath)
    {
        List<ConfigRuleDocument> entries = documents ?? [];
        List<SelectionRule> rules = [];
        for (int index = 0; index < entries.Count; index++)
        {
            ConfigRuleDocument entry = entries[index];
            if (string.IsNullOrWhiteSpace(entry.Project))
            {
                return ConfigErrors.Invalid<IReadOnlyList<SelectionRule>>(
                    $"Filter '{filterName}' has a blank 'project' at {listName}[{index}].",
                    configPath);
            }

            rules.Add(new SelectionRule(Pattern: entry.Project.Trim(), WithDependencies: entry.WithDependencies));
        }

        return Result.Success<IReadOnlyList<SelectionRule>>(rules);
    }

    private static string? NullIfBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

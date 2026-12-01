using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Turns one filter of the configuration file into a filter definition, applying the defaults and the per-filter rules.
/// </summary>
internal static class FilterDefinitionMapper
{
    /// <summary>
    /// Maps one filter, checking its name, output file name and rules.
    /// </summary>
    /// <param name="document">The filter as read from the file.</param>
    /// <param name="index">The position of the filter in the file, used to name a filter that has no name.</param>
    /// <param name="configPath">The configuration file, reported in failures.</param>
    /// <returns>The filter definition, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names the filter.</returns>
    public static Result<FilterSpec> Map(ConfigFilterDocument document, int index, string configPath)
    {
        string filterPath = $"$.filters[{index}]";
        Result<string> nameResult = NameOf(document, index, configPath);
        if (!nameResult.TryGetValue(out string? name))
        {
            nameResult.TryGetError(out Error nameError);
            return Result.Failure<FilterSpec>(nameError);
        }

        Result<OutputSpec> outputResult = OutputOf(document.Output, name, index, configPath);
        if (!outputResult.TryGetValue(out OutputSpec? output))
        {
            outputResult.TryGetError(out Error outputError);
            return Result.Failure<FilterSpec>(outputError);
        }

        Result<IReadOnlyList<SelectionRule>> includeResult =
            RulesOf(
                documents: document.Include,
                listPath: $"{filterPath}.include",
                filterName: name,
                configPath: configPath);
        if (!includeResult.TryGetValue(out IReadOnlyList<SelectionRule>? include))
        {
            includeResult.TryGetError(out Error includeError);
            return Result.Failure<FilterSpec>(includeError);
        }

        Result<IReadOnlyList<SelectionRule>> excludeResult =
            RulesOf(
                documents: document.Exclude,
                listPath: $"{filterPath}.exclude",
                filterName: name,
                configPath: configPath);
        if (!excludeResult.TryGetValue(out IReadOnlyList<SelectionRule>? exclude))
        {
            excludeResult.TryGetError(out Error excludeError);
            return Result.Failure<FilterSpec>(excludeError);
        }

        return Result.Success(new FilterSpec(
            Name: name,
            Solution: NullIfBlank(document.Solution),
            Output: output,
            Include: include,
            Exclude: exclude));
    }

    private static Result<string> NameOf(ConfigFilterDocument document, int index, string configPath)
    {
        string namePath = $"$.filters[{index}].name";
        if (string.IsNullOrWhiteSpace(document.Name))
        {
            return ConfigErrors.Invalid<string>(
                $"The filter at {namePath} is blank. Give every filter a unique name.",
                configPath);
        }

        string name = document.Name.Trim();
        string? problem = NameProblem(name);
        if (problem is not null)
        {
            return ConfigErrors.Invalid<string>(
                $"Filter name '{Shown(name)}' at {namePath} is not a plain name: it {problem}. "
                + "A name must not contain '/', '\\', ':', control characters or Unicode format characters, "
                + "and must not be '.', '..' or a rooted "
                + "path. The name is also the default file name.",
                configPath);
        }

        return Result.Success(name);
    }

    /// <summary>
    /// Describes why a filter name cannot be used as a file name on its own, so that it cannot leave the output folder.
    /// </summary>
    /// <param name="name">The trimmed filter name.</param>
    /// <returns>The reason, or null when the name is plain.</returns>
    private static string? NameProblem(string name)
    {
        if (name is "." or "..")
        {
            return "is '.' or '..'";
        }

        if (name.IndexOfAny(PathSeparators.Both) >= 0)
        {
            return "contains a path separator";
        }

        if (Path.IsPathRooted(name))
        {
            return "is a rooted path";
        }

        string? forbidden = PlainNameRules.ForbiddenCharacterIn(name);
        return forbidden is null ? null : $"contains {forbidden}";
    }

    private static Result<OutputSpec> OutputOf(
        ConfigOutputDocument? output,
        string filterName,
        int index,
        string configPath)
    {
        string? directory = NullIfBlank(output?.Directory);
        string? fileName = NullIfBlank(output?.FileName);
        if (fileName is null)
        {
            // The default file name is the filter name with the extension, so it gets the same device check.
            string defaultFileName = filterName + OutputSpec.Extension;
            if (PlainNameRules.IsWindowsDeviceFileName(defaultFileName))
            {
                return ConfigErrors.Invalid<OutputSpec>(
                    $"Filter name '{Shown(filterName)}' at $.filters[{index}].name gives the default file name "
                    + $"'{Shown(defaultFileName)}', which is a Windows device name. Give the filter another name, "
                    + "or set output.fileName.",
                    configPath);
            }

            return Result.Success(new OutputSpec(Directory: directory, FileName: null));
        }

        return FileNameOf(fileName, filterName, index, configPath).Map(validFileName =>
            new OutputSpec(Directory: directory, FileName: validFileName));
    }

    private static Result<string> FileNameOf(string fileName, string filterName, int index, string configPath)
    {
        string fileNamePath = $"$.filters[{index}].output.fileName";
        if (fileName.IndexOfAny(PathSeparators.Both) >= 0)
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{Shown(filterName)}' has output.fileName '{Shown(fileName)}' at {fileNamePath} "
                + "with a path separator. "
                + "Put the folder in output.directory instead.",
                configPath);
        }

        string? forbidden = PlainNameRules.ForbiddenCharacterIn(fileName);
        if (forbidden is not null)
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{Shown(filterName)}' has output.fileName '{Shown(fileName)}' at {fileNamePath} "
                + $"that contains {forbidden}. "
                + "A file name must not contain ':', control characters or Unicode format characters.",
                configPath);
        }

        if (!fileName.EndsWith(OutputSpec.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{Shown(filterName)}' has output.fileName '{Shown(fileName)}' at {fileNamePath} "
                + $"that does not end in {OutputSpec.Extension}.",
                configPath);
        }

        if (PlainNameRules.IsWindowsDeviceFileName(fileName))
        {
            return ConfigErrors.Invalid<string>(
                $"Filter '{Shown(filterName)}' has output.fileName '{Shown(fileName)}' at {fileNamePath}, "
                + "whose base name is a "
                + "Windows device name (CON, PRN, AUX, NUL, COM1 to COM9 or LPT1 to LPT9). Choose another file name.",
                configPath);
        }

        return Result.Success(fileName);
    }

    private static Result<IReadOnlyList<SelectionRule>> RulesOf(
        List<ConfigRuleDocument>? documents,
        string listPath,
        string filterName,
        string configPath)
    {
        List<ConfigRuleDocument> entries = documents ?? [];
        List<SelectionRule> rules = [];
        for (int index = 0; index < entries.Count; index++)
        {
            ConfigRuleDocument? entry = entries[index];
            if (entry is null)
            {
                return ConfigErrors.Invalid<IReadOnlyList<SelectionRule>>(
                    $"Filter '{Shown(filterName)}' has a null entry at {listPath}[{index}]. Remove "
                    + "it, or give it a 'project'.",
                    configPath);
            }

            if (string.IsNullOrWhiteSpace(entry.Project))
            {
                return ConfigErrors.Invalid<IReadOnlyList<SelectionRule>>(
                    $"Filter '{Shown(filterName)}' has a blank 'project' at {listPath}[{index}].",
                    configPath);
            }

            rules.Add(new SelectionRule(Pattern: entry.Project.Trim(), WithDependencies: entry.WithDependencies));
        }

        return Result.Success<IReadOnlyList<SelectionRule>>(rules);
    }

    /// <summary>
    /// Shortens a name taken from the file for a message, so that a long name cannot flood the output.
    /// </summary>
    private static string Shown(string text)
    {
        return ReferenceText.Shorten(text);
    }

    private static string? NullIfBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}

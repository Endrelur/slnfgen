using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Checks one configuration document against the rules of the format and turns it into the typed configuration. Each
/// rule that fails produces a message that names the filter or field at fault.
/// </summary>
internal sealed class ConfigModelBuilder(string configPath)
{
    /// <summary>
    /// Validates the document and builds the configuration.
    /// </summary>
    /// <param name="document">The document as read from the file.</param>
    /// <param name="configDirectory">The full folder of the configuration file.</param>
    /// <returns>The configuration, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names the rule that failed.</returns>
    public Result<SlnfGenConfig> Build(ConfigDocument document, string configDirectory)
    {
        Result<IReadOnlyList<FilterSpec>> filtersResult =
            ConfigFilterListMapper.Map(document.Filters, configDirectory, configPath);
        if (!filtersResult.TryGetValue(out IReadOnlyList<FilterSpec>? filters))
        {
            return FailureOf(filtersResult);
        }

        Result<string> solutionResult = ResolveSolution(document.Solution, filters);
        if (!solutionResult.TryGetValue(out string? solution))
        {
            return FailureOf(solutionResult);
        }

        Result<Dictionary<string, string>> propertiesResult =
            ConfigPropertiesMapper.Map(document.Properties, configPath);
        if (!propertiesResult.TryGetValue(out Dictionary<string, string>? properties))
        {
            return FailureOf(propertiesResult);
        }

        IReadOnlyList<string>? operatingSystems = null;
        if (document.OperatingSystems is not null)
        {
            Result<IReadOnlyList<string>> systemsResult = ConfigOperatingSystemsMapper.Map(document.OperatingSystems, configPath);
            if (!systemsResult.TryGetValue(out IReadOnlyList<string>? systems))
            {
                return FailureOf(systemsResult);
            }

            operatingSystems = systems;
        }

        MSBuildSdksOption? msbuildSdks = null;
        if (document.MSBuildSdks is not null)
        {
            Result<MSBuildSdksOption> sdksResult = ConfigMSBuildSdksMapper.Map(document.MSBuildSdks, configPath);
            if (!sdksResult.TryGetValue(out MSBuildSdksOption? option))
            {
                return FailureOf(sdksResult);
            }

            msbuildSdks = option;
        }

        return Result.Success(new SlnfGenConfig(
            ConfigDirectory: configDirectory,
            Solution: solution,
            Properties: properties,
            Filters: filters,
            FollowImports: document.FollowImports ?? true,
            OperatingSystems: operatingSystems,
            MSBuildSdks: msbuildSdks));
    }

    private static Result<SlnfGenConfig> FailureOf<T>(Result<T> failed)
    {
        failed.TryGetError(out Error error);
        return Result.Failure<SlnfGenConfig>(error);
    }

    private Result<string> ResolveSolution(string? topLevelSolution, IReadOnlyList<FilterSpec> filters)
    {
        if (!string.IsNullOrWhiteSpace(topLevelSolution))
        {
            return Result.Success(topLevelSolution);
        }

        FilterSpec? filterWithoutSolution = filters.FirstOrDefault(filter => filter.Solution is null);
        if (filterWithoutSolution is null)
        {
            return Result.Success(string.Empty);
        }

        return Invalid<string>(
            $"The top-level 'solution' is missing or blank, and filter '{filterWithoutSolution.Name}' has no "
            + "'solution' of its own. Set the top-level 'solution' or give every filter a 'solution'.");
    }

    private Result<T> Invalid<T>(string message)
    {
        return ConfigErrors.Invalid<T>(message, configPath);
    }
}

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
        return MapFilters(document.Filters).Bind(filters =>
            ResolveSolution(document.Solution, filters).Map(solution => new SlnfGenConfig(
                ConfigDirectory: configDirectory,
                Solution: solution,
                Properties: PropertiesOf(document),
                Filters: filters)));
    }

    private Result<IReadOnlyList<FilterSpec>> MapFilters(List<ConfigFilterDocument> documents)
    {
        if (documents.Count == 0)
        {
            return Invalid<IReadOnlyList<FilterSpec>>("The 'filters' list must contain at least one filter.");
        }

        List<FilterSpec> filters = [];
        HashSet<string> namesSeen = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < documents.Count; index++)
        {
            Result<FilterSpec> mapped = FilterDefinitionMapper.Map(documents[index], index, configPath);
            if (!mapped.TryGetValue(out FilterSpec? filter))
            {
                return Result.Failure<IReadOnlyList<FilterSpec>>(ErrorFrom(mapped));
            }

            if (!namesSeen.Add(filter.Name))
            {
                return Invalid<IReadOnlyList<FilterSpec>>(
                    $"Two filters are named '{filter.Name}'. Filter names must be unique, ignoring case.");
            }

            filters.Add(filter);
        }

        return Result.Success<IReadOnlyList<FilterSpec>>(filters);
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

    private static Dictionary<string, string> PropertiesOf(ConfigDocument document)
    {
        return new Dictionary<string, string>(document.Properties ?? [], StringComparer.OrdinalIgnoreCase);
    }

    private static Error ErrorFrom<T>(Result<T> result)
    {
        result.TryGetError(out Error error);
        return error;
    }

    private Result<T> Invalid<T>(string message)
    {
        return ConfigErrors.Invalid<T>(message, configPath);
    }
}

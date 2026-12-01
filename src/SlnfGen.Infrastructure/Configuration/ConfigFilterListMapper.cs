using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Maps the list of filters of the configuration file, checking that each entry exists and that the filters can be
/// told apart by name and by the output file they write.
/// </summary>
internal static class ConfigFilterListMapper
{
    /// <summary>
    /// Maps the filters of the file, in order. Checks that they are present, not null, have unique names and write
    /// different output files.
    /// </summary>
    /// <param name="documents">The filters as read from the file. Null when the file has no filters list.</param>
    /// <param name="configDirectory">The full folder of the configuration file.</param>
    /// <param name="configPath">The configuration file, reported in failures.</param>
    /// <returns>The filters in file order, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names the problem.</returns>
    public static Result<IReadOnlyList<FilterSpec>> Map(
        List<ConfigFilterDocument>? documents,
        string configDirectory,
        string configPath)
    {
        if (documents is null)
        {
            return ConfigErrors.Invalid<IReadOnlyList<FilterSpec>>(
                "The 'filters' value at $.filters is null. It must be a list with at least one filter.",
                configPath);
        }

        if (documents.Count == 0)
        {
            return ConfigErrors.Invalid<IReadOnlyList<FilterSpec>>("The 'filters' list must contain at least one filter.",
                configPath);
        }

        List<FilterSpec> filters = [];
        HashSet<string> namesSeen = new(StringComparer.OrdinalIgnoreCase);
        for (int index = 0; index < documents.Count; index++)
        {
            ConfigFilterDocument? document = documents[index];
            if (document is null)
            {
                return ConfigErrors.Invalid<IReadOnlyList<FilterSpec>>(
                    $"The filter at $.filters[{index}] is null. Give it a name, or remove it.",
                configPath);
            }

            Result<FilterSpec> mapped = FilterDefinitionMapper.Map(document, index, configPath);
            if (!mapped.TryGetValue(out FilterSpec? filter))
            {
                mapped.TryGetError(out Error error);
                return Result.Failure<IReadOnlyList<FilterSpec>>(error);
            }

            if (!namesSeen.Add(filter.Name))
            {
                return ConfigErrors.Invalid<IReadOnlyList<FilterSpec>>(
                    $"Two filters are named '{filter.Name}'. Filter names must be unique, ignoring case.",
                configPath);
            }

            filters.Add(filter);
        }

        return ConfigOutputFiles.RequireUnique(filters, configDirectory, configPath);
    }
}

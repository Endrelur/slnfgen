using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Checks that the filters of one configuration write different output files. Two filters that write the same file
/// would overwrite each other, so the configuration is rejected and both filters are named.
/// </summary>
internal static class ConfigOutputFiles
{
    /// <summary>
    /// Checks that no two filters resolve to the same output file, comparing the full paths ignoring case.
    /// </summary>
    /// <param name="filters">The filters of the configuration, in file order.</param>
    /// <param name="configDirectory">The full folder of the configuration file, which relative output folders resolve against.</param>
    /// <param name="configPath">The configuration file, reported in failures.</param>
    /// <returns>The same filters, or a <see cref="ErrorCode.ConfigInvalid"/> failure that names both filters.</returns>
    public static Result<IReadOnlyList<FilterSpec>> RequireUnique(
        IReadOnlyList<FilterSpec> filters,
        string configDirectory,
        string configPath)
    {
        var configFolder = ProjectPath.From(configDirectory);
        Dictionary<ProjectPath, string> filterNameByFile = [];
        foreach (FilterSpec filter in filters)
        {
            Result<ProjectPath> outputFile = OutputFileOf(filter, configDirectory, configFolder);
            if (!outputFile.TryGetValue(out ProjectPath fullPath))
            {
                return Result.Failure<IReadOnlyList<FilterSpec>>(ErrorOf(outputFile));
            }

            if (filterNameByFile.TryGetValue(fullPath, out string? otherFilterName))
            {
                return Result.Failure<IReadOnlyList<FilterSpec>>(new Error(
                    Code: ErrorCode.ConfigInvalid,
                    Message: $"Filters '{otherFilterName}' and '{filter.Name}' both write '{fullPath}'. Give each "
                        + "filter its own output.fileName or output.directory. File names are compared ignoring case.",
                    Path: configPath));
            }

            filterNameByFile.Add(fullPath, filter.Name);
        }

        return Result.Success(filters);
    }

    private static Result<ProjectPath> OutputFileOf(FilterSpec filter, string configDirectory, ProjectPath configFolder)
    {
        // A path the file system cannot hold is a configuration error. The path that is compared is the one that the
        // write uses, so this probe only refuses; it never decides whether two filters collide.
        string directory = filter.Output.Directory ?? string.Empty;
        string fileName = filter.Output.FileNameFor(filter.Name);
        BoundaryFailure failure = new(
            ErrorCode.ConfigInvalid,
            Path: directory,
            Description: $"Output folder of filter '{filter.Name}'");
        Result<string> holdable = BoundaryGuard.Run(
            failure,
            () => Path.GetFullPath(Path.Combine(configDirectory, directory, fileName)));
        return holdable.Map(_ => filter.Output.PathIn(configFolder, filter.Name));
    }

    private static Error ErrorOf<T>(Result<T> result)
    {
        result.TryGetError(out Error error);
        return error;
    }
}

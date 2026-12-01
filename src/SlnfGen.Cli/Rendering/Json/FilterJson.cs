using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Cli.Rendering.Json;

/// <summary>
/// One filter outcome as the JSON output shows it.
/// </summary>
/// <param name="Name">The filter name from the configuration.</param>
/// <param name="OutputPath">The path of the filter file.</param>
/// <param name="ProjectCount">The number of projects the filter lists.</param>
/// <param name="Change">The change in lower case: new, unchanged or changed.</param>
/// <param name="Written">The write in lower case: written or unchanged, or null for a preview.</param>
/// <param name="Added">The projects that the filter adds.</param>
/// <param name="Removed">The projects that the filter removes.</param>
/// <param name="SolutionPathChanged">True when the solution path inside the filter differs.</param>
internal sealed record FilterJson(
    string Name,
    string OutputPath,
    int ProjectCount,
    string Change,
    string? Written,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    bool SolutionPathChanged)
{
    /// <summary>
    /// Converts a filter outcome to its JSON shape.
    /// </summary>
    /// <param name="outcome">The outcome to convert.</param>
    /// <returns>The JSON shape of the outcome.</returns>
    public static FilterJson From(FilterOutcome outcome)
    {
        return new FilterJson(
            Name: outcome.FilterName,
            OutputPath: outcome.OutputPath,
            ProjectCount: outcome.ProjectCount,
            Change: EnumNames.Lower(outcome.Diff.Kind),
            Written: outcome.Written is { } written ? EnumNames.Lower(written) : null,
            Added: ProjectValues(outcome.Diff.Added),
            Removed: ProjectValues(outcome.Diff.Removed),
            SolutionPathChanged: outcome.Diff.SolutionPathChanged);
    }

    private static List<string> ProjectValues(IReadOnlyList<ProjectPath> projects)
    {
        return projects.Select(project => project.Value).ToList();
    }
}

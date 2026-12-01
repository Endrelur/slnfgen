using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Diff;

/// <summary>
/// Compares a generated solution filter with the one on disk, so that the report can say what would change.
/// </summary>
internal sealed class FilterDiffer : IFilterDiffer
{
    /// <summary>
    /// Describes how a generated filter differs from the existing one.
    /// </summary>
    /// <param name="existing">The filter on disk, or null when no file exists yet.</param>
    /// <param name="generated">The filter that generation produced.</param>
    /// <returns>The kind of change, the added and removed projects, and whether the solution path changed.</returns>
    public FilterDiff Diff(SolutionFilter? existing, SolutionFilter generated)
    {
        if (existing is null)
        {
            return new FilterDiff(
                Kind: FilterChangeKind.New,
                Added: SortedProjects(generated.Projects),
                Removed: [],
                SolutionPathChanged: false);
        }

        return CompareWithExisting(existing, generated);
    }

    private static FilterDiff CompareWithExisting(SolutionFilter existing, SolutionFilter generated)
    {
        HashSet<ProjectPath> existingProjects = [.. existing.Projects];
        HashSet<ProjectPath> generatedProjects = [.. generated.Projects];

        IEnumerable<ProjectPath> addedProjects =
            generated.Projects.Where(project => !existingProjects.Contains(project));
        IEnumerable<ProjectPath> removedProjects =
            existing.Projects.Where(project => !generatedProjects.Contains(project));
        List<ProjectPath> added = SortedProjects(addedProjects);
        List<ProjectPath> removed = SortedProjects(removedProjects);
        bool solutionPathChanged = !SamePath(existing.SolutionPath, generated.SolutionPath);

        bool hasChanges = added.Count > 0 || removed.Count > 0 || solutionPathChanged;
        FilterChangeKind kind = hasChanges ? FilterChangeKind.Changed : FilterChangeKind.Unchanged;
        return new FilterDiff(
            Kind: kind,
            Added: added,
            Removed: removed,
            SolutionPathChanged: solutionPathChanged);
    }

    private static bool SamePath(string first, string second)
    {
        var firstPath = ProjectPath.From(first);
        var secondPath = ProjectPath.From(second);
        return firstPath.Equals(secondPath);
    }

    private static List<ProjectPath> SortedProjects(IEnumerable<ProjectPath> projects)
    {
        return projects
            .Distinct()
            .OrderBy(project => project.Value, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}

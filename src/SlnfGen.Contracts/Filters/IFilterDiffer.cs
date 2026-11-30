using SlnfGen.Domain.Filters;

namespace SlnfGen.Contracts.Filters;

/// <summary>
/// Compares a generated filter with the filter already on disk, so that the report can show what would change.
/// </summary>
public interface IFilterDiffer
{
    /// <summary>
    /// Describes how a generated filter differs from the existing one.
    /// </summary>
    /// <param name="existing">The filter on disk, or null when no file exists yet.</param>
    /// <param name="generated">The filter that generation produced.</param>
    /// <returns>The kind of change, the added and removed projects, and whether the solution path changed.</returns>
    FilterDiff Diff(SolutionFilter? existing, SolutionFilter generated);
}

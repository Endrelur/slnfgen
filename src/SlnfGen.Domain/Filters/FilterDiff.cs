using SlnfGen.Domain.Projects;

namespace SlnfGen.Domain.Filters;

/// <summary>
/// The difference between an existing filter file and the one that would be generated.
/// </summary>
/// <param name="Kind">Whether the file is new, unchanged or changed.</param>
/// <param name="Added">Projects that the generated filter lists and the existing file does not.</param>
/// <param name="Removed">Projects that the existing file lists and the generated filter does not.</param>
/// <param name="SolutionPathChanged">True when the solution path inside the filter differs.</param>
public sealed record FilterDiff(
    FilterChangeKind Kind,
    IReadOnlyList<ProjectPath> Added,
    IReadOnlyList<ProjectPath> Removed,
    bool SolutionPathChanged);

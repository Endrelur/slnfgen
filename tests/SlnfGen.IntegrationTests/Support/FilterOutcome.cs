namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The outcome of one filter in a generate report: where its file is, how many projects it lists, and what changed.
/// </summary>
/// <param name="Name">The name of the filter from the configuration.</param>
/// <param name="OutputPath">The full path of the filter file.</param>
/// <param name="ProjectCount">The number of projects the filter lists.</param>
/// <param name="Change">The change against the file on disk: new, unchanged or changed.</param>
/// <param name="Written">The write outcome, or null for a preview.</param>
/// <param name="Added">The projects the filter adds compared with the file on disk.</param>
/// <param name="Removed">The projects the filter removes compared with the file on disk.</param>
/// <param name="SolutionPathChanged">True when the solution path inside the filter differs.</param>
internal sealed record FilterOutcome(
    string Name,
    string OutputPath,
    int ProjectCount,
    string Change,
    string? Written,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    bool SolutionPathChanged);

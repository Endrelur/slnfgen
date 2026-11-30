using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;

namespace SlnfGen.Contracts.Generate;

/// <summary>
/// What generation did for one filter, for the report.
/// </summary>
/// <param name="FilterName">The name of the filter from the configuration.</param>
/// <param name="OutputPath">The path of the filter file that was or would be written.</param>
/// <param name="ProjectCount">The number of projects the filter lists.</param>
/// <param name="Diff">How the generated filter differs from the file on disk.</param>
/// <param name="Written">What the write did, or null when nothing was written.</param>
public sealed record FilterOutcome(
    string FilterName,
    string OutputPath,
    int ProjectCount,
    FilterDiff Diff,
    WriteOutcome? Written);

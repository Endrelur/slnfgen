using SlnfGen.Domain.Findings;

namespace SlnfGen.Contracts.Generate;

/// <summary>
/// The complete result of a generate run, which the command renders as text or JSON.
/// </summary>
/// <param name="Filters">One outcome per filter, in configuration order.</param>
/// <param name="Findings">Warnings and errors found across the run.</param>
/// <param name="HasDrift">True when any filter differs from the file on disk or is missing.</param>
public sealed record GenerationReport(
    IReadOnlyList<FilterOutcome> Filters,
    IReadOnlyList<Finding> Findings,
    bool HasDrift);

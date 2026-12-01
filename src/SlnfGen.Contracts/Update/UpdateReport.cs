using SlnfGen.Domain.Versions;

namespace SlnfGen.Contracts.Update;

/// <summary>
/// The result of an update run, for the command to show.
/// </summary>
/// <param name="Current">The version of the running executable.</param>
/// <param name="Target">The release the run compared with: the latest stable release, or the version given with --version.</param>
/// <param name="Outcome">What the run found or did.</param>
/// <param name="ReplacedPath">The executable that was replaced, or null when nothing was replaced.</param>
public sealed record UpdateReport(
    SemanticVersion Current,
    SemanticVersion Target,
    UpdateOutcome Outcome,
    string? ReplacedPath);

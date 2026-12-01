using SlnfGen.Domain.Versions;

namespace SlnfGen.Contracts.Update;

/// <summary>
/// The options of one update run.
/// </summary>
/// <param name="CurrentVersion">The version of the running executable.</param>
/// <param name="TargetVersion">The version the user asked for with --version, or null for the latest stable release.</param>
/// <param name="CheckOnly">True when the run only reports, and changes nothing.</param>
public sealed record UpdateRequest(SemanticVersion CurrentVersion, SemanticVersion? TargetVersion, bool CheckOnly);

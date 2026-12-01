using SlnfGen.Domain.Versions;

namespace SlnfGen.Application.Update;

/// <summary>
/// The release that an update compares with: its version and the checksum entry of the archive for the running platform.
/// </summary>
/// <param name="Version">The version of the release.</param>
/// <param name="Archive">The checksum entry of the archive for the running platform.</param>
internal sealed record SelectedRelease(SemanticVersion Version, ChecksumEntry Archive);

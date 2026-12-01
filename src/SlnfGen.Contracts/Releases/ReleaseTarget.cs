using SlnfGen.Domain.Versions;

namespace SlnfGen.Contracts.Releases;

/// <summary>
/// Names the release that a feed call is about: the latest stable release, or one version.
/// </summary>
/// <param name="Version">The version, or null for the latest stable release.</param>
public sealed record ReleaseTarget(SemanticVersion? Version)
{
    /// <summary>
    /// Gets the target of the latest stable release.
    /// </summary>
    public static ReleaseTarget Latest
    {
        get
        {
            return new ReleaseTarget(Version: null);
        }
    }

    /// <summary>
    /// Creates the target of one version.
    /// </summary>
    /// <param name="version">The version of the release.</param>
    /// <returns>The target.</returns>
    public static ReleaseTarget ForVersion(SemanticVersion version)
    {
        return new ReleaseTarget(Version: version);
    }
}

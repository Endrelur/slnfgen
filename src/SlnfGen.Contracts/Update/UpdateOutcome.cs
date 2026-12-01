namespace SlnfGen.Contracts.Update;

/// <summary>
/// What an update run found or did, comparing the running version with the release.
/// </summary>
public enum UpdateOutcome
{
    /// <summary>
    /// The running version is the release, or the latest stable release is not newer than the running version.
    /// </summary>
    UpToDate,

    /// <summary>
    /// A newer release exists and the run only checked.
    /// </summary>
    UpdateAvailable,

    /// <summary>
    /// A different, older release was requested with --version and the run only checked.
    /// </summary>
    DowngradeAvailable,

    /// <summary>
    /// A newer release was installed.
    /// </summary>
    Updated,

    /// <summary>
    /// An older release was installed because the user asked for it with --version.
    /// </summary>
    Downgraded,
}

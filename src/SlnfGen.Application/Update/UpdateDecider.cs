using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Versions;

namespace SlnfGen.Application.Update;

/// <summary>
/// Decides the outcome of an update from the running version, the release and the options. The latest stable release is
/// never installed when it is older than the running version, and an older version is installed only when it was asked for.
/// </summary>
internal static class UpdateDecider
{
    /// <summary>
    /// Decides the outcome of a run.
    /// </summary>
    /// <param name="current">The version of the running executable.</param>
    /// <param name="target">The release the run compares with.</param>
    /// <param name="explicitTarget">True when the user named the version with --version.</param>
    /// <param name="checkOnly">True when the run only reports.</param>
    /// <returns>The outcome of the run.</returns>
    public static UpdateOutcome Decide(SemanticVersion current, SemanticVersion target, bool explicitTarget, bool checkOnly)
    {
        int order = SemanticVersion.Compare(target, current);
        if (order == 0 || (order < 0 && !explicitTarget))
        {
            return UpdateOutcome.UpToDate;
        }

        bool isNewer = order > 0;
        if (checkOnly)
        {
            return isNewer ? UpdateOutcome.UpdateAvailable : UpdateOutcome.DowngradeAvailable;
        }

        return isNewer ? UpdateOutcome.Updated : UpdateOutcome.Downgraded;
    }
}

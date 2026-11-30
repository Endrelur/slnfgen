using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.FileSystem;

/// <summary>
/// Decides whether a folder accepts new files by creating and removing a probe file in it.
/// </summary>
internal static class WritePermissionProbe
{
    private const string ProbeDescription = "Folder";
    private const string ProbeFilePrefix = ".slnfgen-write-probe-";

    /// <summary>
    /// Checks whether a file can be created in a folder.
    /// </summary>
    /// <param name="directory">The full path of an existing folder.</param>
    /// <returns>True when the probe file could be created.</returns>
    public static bool CanWriteTo(string directory)
    {
        // Permission bits and ACLs do not reliably show a read-only mount or a denied folder. Creating a file is the
        // only check that matches what generation does, so the probe creates one with a unique name.
        string probePath = Path.Combine(directory, $"{ProbeFilePrefix}{Guid.NewGuid():N}");
        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, probePath, ProbeDescription);
        Result created = BoundaryGuard.RunAction(failure, () => File.Create(probePath).Dispose());
        if (created.IsFailure)
        {
            return false;
        }

        // A failed cleanup does not change the answer: the folder was writable, which is what was asked.
        _ = BoundaryGuard.RunAction(failure, () => File.Delete(probePath));
        return true;
    }
}

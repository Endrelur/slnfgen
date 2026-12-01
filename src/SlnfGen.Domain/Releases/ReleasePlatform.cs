using SlnfGen.Domain.Results;

namespace SlnfGen.Domain.Releases;

/// <summary>
/// A platform that has a release build: its runtime identifier, the archive format it is shipped in, and the name of its
/// executable inside the archive. The three platforms are the whole list of release builds.
/// </summary>
/// <param name="RuntimeIdentifier">The runtime identifier, such as <c>linux-x64</c>.</param>
/// <param name="ArchiveExtension">The archive extension without the dot, such as <c>tar.gz</c> or <c>zip</c>.</param>
/// <param name="ExecutableName">The file name of the executable inside the archive, such as <c>slnfgen.exe</c>.</param>
public sealed record ReleasePlatform(string RuntimeIdentifier, string ArchiveExtension, string ExecutableName)
{
    private static readonly ReleasePlatform LinuxX64 = new("linux-x64", "tar.gz", "slnfgen");
    private static readonly ReleasePlatform OsxArm64 = new("osx-arm64", "tar.gz", "slnfgen");
    private static readonly ReleasePlatform WindowsX64 = new("win-x64", "zip", "slnfgen.exe");

    /// <summary>
    /// Gets every platform that has a release build, in the order the release lists them.
    /// </summary>
    public static IReadOnlyList<ReleasePlatform> All { get; } = [LinuxX64, WindowsX64, OsxArm64];

    /// <summary>
    /// Finds the release platform for a runtime identifier.
    /// </summary>
    /// <param name="runtimeIdentifier">The runtime identifier, such as <c>win-x64</c>.</param>
    /// <returns>The platform, or an <see cref="ErrorCode.UpdateUnsupportedPlatform"/> failure when it has no release build.</returns>
    public static Result<ReleasePlatform> Find(string runtimeIdentifier)
    {
        ReleasePlatform? platform = All.FirstOrDefault(candidate => string.Equals(candidate.RuntimeIdentifier, runtimeIdentifier, StringComparison.Ordinal));
        if (platform is null)
        {
            Error error = new(
                Code: ErrorCode.UpdateUnsupportedPlatform,
                Message: $"There is no slnfgen release build for '{runtimeIdentifier}'. Supported: linux-x64, win-x64, osx-arm64.",
                Path: null);
            return Result.Failure<ReleasePlatform>(error);
        }

        return Result.Success(platform);
    }
}

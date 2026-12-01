using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;

namespace SlnfGen.Domain.Releases;

/// <summary>
/// Names the archives of a release. An archive is named <c>slnfgen-&lt;version&gt;-&lt;rid&gt;.&lt;ext&gt;</c>, so its version and
/// platform can be read from the name alone.
/// </summary>
public static class ReleaseArchives
{
    private const string Prefix = "slnfgen-";

    /// <summary>
    /// Checks whether a file name has the shape of a release archive, before the platform and version are read.
    /// </summary>
    /// <param name="fileName">The file name to check.</param>
    /// <returns>True for a name that starts with <c>slnfgen-</c> and ends with an archive extension.</returns>
    public static bool IsArchiveName(string fileName)
    {
        return fileName.StartsWith(Prefix, StringComparison.Ordinal)
            && (fileName.EndsWith(".tar.gz", StringComparison.Ordinal) || fileName.EndsWith(".zip", StringComparison.Ordinal));
    }

    /// <summary>
    /// Reads the version and the platform from the name of a release archive.
    /// </summary>
    /// <param name="fileName">The file name, such as <c>slnfgen-0.2.0-win-x64.zip</c>.</param>
    /// <returns>The archive, or an <see cref="ErrorCode.UpdateFeedInvalid"/> failure when the name is not an archive of a known platform or its version is not valid.</returns>
    public static Result<ReleaseArchive> Parse(string fileName)
    {
        foreach (ReleasePlatform platform in ReleasePlatform.All)
        {
            string suffix = $"-{platform.RuntimeIdentifier}.{platform.ArchiveExtension}";
            if (!IsArchiveName(fileName) || !fileName.EndsWith(suffix, StringComparison.Ordinal))
            {
                continue;
            }

            // A name that is shorter than the prefix and the suffix together has no room for a version.
            int versionLength = fileName.Length - Prefix.Length - suffix.Length;
            if (versionLength <= 0)
            {
                return Result.Failure<ReleaseArchive>(InvalidName(fileName));
            }

            string versionText = fileName.Substring(Prefix.Length, versionLength);
            Result<SemanticVersion> version = SemanticVersion.Parse(versionText);
            if (version.TryGetValue(out SemanticVersion? value))
            {
                return Result.Success(new ReleaseArchive(fileName, value, platform));
            }

            return Result.Failure<ReleaseArchive>(InvalidName(fileName));
        }

        return Result.Failure<ReleaseArchive>(InvalidName(fileName));
    }

    /// <summary>
    /// Builds the file name of the archive of one version for one platform.
    /// </summary>
    /// <param name="version">The version of the release.</param>
    /// <param name="platform">The platform the archive is built for.</param>
    /// <returns>The file name, such as <c>slnfgen-0.2.0-linux-x64.tar.gz</c>.</returns>
    public static string FileNameFor(SemanticVersion version, ReleasePlatform platform)
    {
        return $"{Prefix}{version}-{platform.RuntimeIdentifier}.{platform.ArchiveExtension}";
    }

    private static Error InvalidName(string fileName)
    {
        return new Error(
            Code: ErrorCode.UpdateFeedInvalid,
            Message: $"The release lists '{fileName}', which is not a slnfgen archive name for a supported platform.",
            Path: null);
    }
}

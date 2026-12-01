using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Domain.Versions;

namespace SlnfGen.Application.Update;

/// <summary>
/// Finds the release that a checksum list describes: every archive it lists must have one version, the requested version
/// when one was given, and the archive for the running platform must be listed.
/// </summary>
internal static class ReleaseSelector
{
    /// <summary>
    /// Selects the release and the archive of the platform from a checksum list.
    /// </summary>
    /// <param name="entries">The entries of the checksum list, in file order.</param>
    /// <param name="platform">The platform of this machine.</param>
    /// <param name="requested">The version the user asked for, or null for the latest stable release.</param>
    /// <returns>The selected release, or a failure: <see cref="ErrorCode.UpdateAssetMissing"/> when the platform has no archive, or <see cref="ErrorCode.UpdateFeedInvalid"/> when the list is inconsistent.</returns>
    public static Result<SelectedRelease> Select(
        IReadOnlyList<ChecksumEntry> entries,
        ReleasePlatform platform,
        SemanticVersion? requested)
    {
        Result<List<ReleaseArchive>> archives = ReadArchives(entries);
        return archives.Bind(list => SelectFrom(list, entries, platform, requested));
    }

    private static Result<List<ReleaseArchive>> ReadArchives(IReadOnlyList<ChecksumEntry> entries)
    {
        List<ReleaseArchive> archives = [];
        foreach (ChecksumEntry entry in entries.Where(entry => ReleaseArchives.IsArchiveName(entry.FileName)))
        {
            Result<ReleaseArchive> archive = ReleaseArchives.Parse(entry.FileName);
            if (archive.TryGetError(out Error error))
            {
                return Result.Failure<List<ReleaseArchive>>(error);
            }

            archive.TryGetValue(out ReleaseArchive? value);
            archives.Add(value!);
        }

        return Result.Success(archives);
    }

    private static Result<SelectedRelease> SelectFrom(
        List<ReleaseArchive> archives,
        IReadOnlyList<ChecksumEntry> entries,
        ReleasePlatform platform,
        SemanticVersion? requested)
    {
        if (archives.Count == 0)
        {
            return Result.Failure<SelectedRelease>(UpdateErrors.AssetMissing(platform, requested));
        }

        if (archives.Select(archive => archive.FileName).Distinct(StringComparer.Ordinal).Count() != archives.Count)
        {
            return Result.Failure<SelectedRelease>(UpdateErrors.FeedInvalid("SHA256SUMS lists an archive twice."));
        }

        Result<SemanticVersion> version = ResolveVersion(archives, requested);
        if (version.TryGetError(out Error versionError))
        {
            return Result.Failure<SelectedRelease>(versionError);
        }

        ReleaseArchive? archive = archives.FirstOrDefault(candidate => candidate.Platform == platform);
        if (archive is null)
        {
            return Result.Failure<SelectedRelease>(UpdateErrors.AssetMissing(platform, requested));
        }

        ChecksumEntry checksum = entries.Single(entry => string.Equals(entry.FileName, archive.FileName, StringComparison.Ordinal));
        version.TryGetValue(out SemanticVersion? resolved);
        return Result.Success(new SelectedRelease(resolved!, checksum));
    }

    private static Result<SemanticVersion> ResolveVersion(List<ReleaseArchive> archives, SemanticVersion? requested)
    {
        var versions = archives.Select(archive => archive.Version).Distinct().ToList();
        if (versions.Count > 1)
        {
            string listed = string.Join(" and ", versions.Select(version => version.ToString()));
            return Result.Failure<SemanticVersion>(UpdateErrors.FeedInvalid(
                $"SHA256SUMS lists archives of more than one version ({listed}). The release is damaged. Nothing was changed."));
        }

        SemanticVersion archiveVersion = versions[0];
        if (requested is not null)
        {
            return SemanticVersion.Compare(archiveVersion, requested) == 0
                ? Result.Success(archiveVersion)
                : Result.Failure<SemanticVersion>(UpdateErrors.FeedInvalid(
                    $"The release for {requested} lists archives for {archiveVersion}. Nothing was changed."));
        }

        if (archiveVersion.IsPreRelease)
        {
            return Result.Failure<SemanticVersion>(UpdateErrors.FeedInvalid(
                $"The latest release is the pre-release {archiveVersion}. slnfgen update installs stable releases. Use --version to install a pre-release."));
        }

        return Result.Success(archiveVersion);
    }
}

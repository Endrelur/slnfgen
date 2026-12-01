using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Files;
using SlnfGen.Contracts.Install;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Update;

/// <summary>
/// Runs <c>slnfgen update</c>. It finds the install and its platform before any network call, reads the release, decides
/// the outcome, and only when an install is needed checks the folder, downloads and verifies the archive, extracts the
/// executable and replaces the installed one. Any failure before the replacement leaves the installed executable unchanged.
/// </summary>
internal sealed class UpdateUseCase(
    IInstallInspector inspector,
    IReleaseFeed feed,
    IArchiveExtractor extractor,
    IBinaryReplacer replacer,
    IProgressReporter progress) : IUpdateUseCase
{
    private const string CheckingPhase = "Checking the release";
    private const string VerifyingPhase = "Verifying the download";
    private const string InstallingPhase = "Installing";

    /// <summary>
    /// Runs one update: resolves the release, decides the outcome, and installs the release when that is needed.
    /// </summary>
    /// <param name="request">The running version, the requested version and whether the run only checks.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or the failure that stopped the run.</returns>
    public Result<UpdateReport> Execute(UpdateRequest request, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<UpdateReport>(CancellationErrors.Cancelled());
        }

        return LocateSite().Bind(site => FindRelease(request, site, cancellationToken)
            .Bind(release => Apply(request, site, release, cancellationToken)));
    }

    private Result<UpdateSite> LocateSite()
    {
        return inspector.LocateExecutable().Bind(executable => inspector.CurrentPlatform()
            .Map(platform => new UpdateSite(executable, platform)));
    }

    private Result<SelectedRelease> FindRelease(UpdateRequest request, UpdateSite site, CancellationToken cancellationToken)
    {
        ReleaseTarget target = request.TargetVersion is null
            ? ReleaseTarget.Latest
            : ReleaseTarget.ForVersion(request.TargetVersion);
        return RunPhase(CheckingPhase, () => feed.ReadChecksums(target, UpdateLimits.MaxChecksumBytes, cancellationToken)
            .Bind(ReleaseChecksums.Parse)
            .Bind(entries => ReleaseSelector.Select(entries, site.Platform, request.TargetVersion)));
    }

    private Result<UpdateReport> Apply(
        UpdateRequest request,
        UpdateSite site,
        SelectedRelease release,
        CancellationToken cancellationToken)
    {
        bool explicitTarget = request.TargetVersion is not null;
        UpdateOutcome outcome = UpdateDecider.Decide(request.CurrentVersion, release.Version, explicitTarget, request.CheckOnly);
        if (outcome is UpdateOutcome.UpToDate or UpdateOutcome.UpdateAvailable or UpdateOutcome.DowngradeAvailable)
        {
            return Result.Success(Report(request, release, outcome, replacedPath: null));
        }

        return Install(request, site, release, outcome, cancellationToken);
    }

    private Result<UpdateReport> Install(
        UpdateRequest request,
        UpdateSite site,
        SelectedRelease release,
        UpdateOutcome outcome,
        CancellationToken cancellationToken)
    {
        // The folder is checked before the download, so a folder that cannot take the new file fails without a download.
        Result writable = inspector.CheckWritable(site.Executable.Directory);
        if (writable.TryGetError(out Error writableError))
        {
            return Result.Failure<UpdateReport>(writableError);
        }

        return Download(release, cancellationToken)
            .Bind(archive => InstallArchive(archive, request, site, release, outcome, cancellationToken));
    }

    private Result<DownloadedArchive> Download(SelectedRelease release, CancellationToken cancellationToken)
    {
        var target = ReleaseTarget.ForVersion(release.Version);
        return feed.DownloadArchive(target, release.Archive.FileName, UpdateLimits.MaxArchiveBytes, progress, cancellationToken)
            .Bind(archive => RunPhase(VerifyingPhase, () => VerifyDigest(archive, release.Archive)));
    }

    /// <summary>
    /// Compares the digest of the download with the digest that the release lists. A mismatch removes the download.
    /// </summary>
    private static Result<DownloadedArchive> VerifyDigest(DownloadedArchive archive, ChecksumEntry expected)
    {
        if (string.Equals(archive.Sha256Hex, expected.Sha256Hex, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success(archive);
        }

        archive.Dispose();
        return Result.Failure<DownloadedArchive>(UpdateErrors.ChecksumMismatch(expected.FileName));
    }

    private Result<UpdateReport> InstallArchive(
        DownloadedArchive archive,
        UpdateRequest request,
        UpdateSite site,
        SelectedRelease release,
        UpdateOutcome outcome,
        CancellationToken cancellationToken)
    {
        using DownloadedArchive downloaded = archive;
        if (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<UpdateReport>(CancellationErrors.Cancelled());
        }

        Result<TemporaryFile> extracted = extractor.ExtractExecutable(
            downloaded.Path,
            site.Platform,
            site.Executable.Directory,
            UpdateLimits.MaxExecutableBytes);
        return extracted.Bind(newExecutable => ReplaceExecutable(newExecutable, request, site, release, outcome));
    }

    private Result<UpdateReport> ReplaceExecutable(
        TemporaryFile newExecutable,
        UpdateRequest request,
        UpdateSite site,
        SelectedRelease release,
        UpdateOutcome outcome)
    {
        using TemporaryFile replacement = newExecutable;
        Result replaced = RunPhase(InstallingPhase, () => replacer.Replace(site.Executable.Path, replacement.Path));
        if (replaced.TryGetError(out Error replaceError))
        {
            return Result.Failure<UpdateReport>(replaceError);
        }

        return Result.Success(Report(request, release, outcome, replacedPath: site.Executable.Path));
    }

    private static UpdateReport Report(UpdateRequest request, SelectedRelease release, UpdateOutcome outcome, string? replacedPath)
    {
        return new UpdateReport(
            Current: request.CurrentVersion,
            Target: release.Version,
            Outcome: outcome,
            ReplacedPath: replacedPath);
    }

    /// <summary>
    /// Runs one step inside a progress phase, so that the phase is always closed, whether the step succeeded or not.
    /// </summary>
    private T RunPhase<T>(string phase, Func<T> step)
    {
        progress.Start(phase, 1);
        try
        {
            return step();
        }
        finally
        {
            progress.Advance();
            progress.Complete();
        }
    }
}

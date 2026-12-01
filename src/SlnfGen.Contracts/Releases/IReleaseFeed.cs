using SlnfGen.Contracts.Progress;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Releases;

/// <summary>
/// Reads the static files of a release: the checksum list and the archives. It uses no API, only the release file paths.
/// </summary>
public interface IReleaseFeed
{
    /// <summary>
    /// Reads the SHA256SUMS file of a release.
    /// </summary>
    /// <param name="target">The release: the latest stable release, or one version.</param>
    /// <param name="maxBytes">The largest file that is accepted. A larger file is a failure.</param>
    /// <param name="cancellationToken">Stops the request when the user cancels it.</param>
    /// <returns>The text of the file, or a failure that names the reason.</returns>
    Result<string> ReadChecksums(ReleaseTarget target, long maxBytes, CancellationToken cancellationToken);

    /// <summary>
    /// Downloads one archive of a release to a temporary file, and computes its SHA-256 digest while the bytes are written.
    /// </summary>
    /// <param name="target">The release: the latest stable release, or one version.</param>
    /// <param name="fileName">The archive name, such as <c>slnfgen-0.2.0-linux-x64.tar.gz</c>.</param>
    /// <param name="maxBytes">The largest archive that is accepted. A larger archive is a failure and its partial file is removed.</param>
    /// <param name="progress">Receives the download progress.</param>
    /// <param name="cancellationToken">Stops the download when the user cancels it.</param>
    /// <returns>The downloaded file and its digest. Disposing it removes the file. Or a failure, with no file left behind.</returns>
    Result<DownloadedArchive> DownloadArchive(
        ReleaseTarget target,
        string fileName,
        long maxBytes,
        IProgressReporter progress,
        CancellationToken cancellationToken);
}

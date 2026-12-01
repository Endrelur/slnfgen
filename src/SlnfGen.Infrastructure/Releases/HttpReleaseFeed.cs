using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Probes;
using System.Net;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Reads the static release files over HTTPS. It requests the checksum list and the archives by their paths, follows at most
/// five redirects that the redirect policy allows, and refuses a file that is larger than its limit. It never uses the GitHub
/// API.
/// </summary>
internal sealed class HttpReleaseFeed(
    Func<HttpClient> createClient,
    IEnvironmentVariables variables,
    string temporaryDirectory,
    string userAgent,
    ReleaseDeadlines deadlines) : IReleaseFeed, IDisposable
{
    private readonly HttpClient client = createClient();

    private const int MaxRedirects = 5;
    private const string ChecksumsFileName = "SHA256SUMS";
    private const string FileDescription = "Release file";

    /// <summary>
    /// Reads the SHA256SUMS file of a release.
    /// </summary>
    /// <param name="target">The release: the latest stable release, or one version.</param>
    /// <param name="maxBytes">The largest file that is accepted.</param>
    /// <param name="cancellationToken">Stops the request when the user cancels it.</param>
    /// <returns>The text of the file, or a failure that names the reason.</returns>
    public Result<string> ReadChecksums(ReleaseTarget target, long maxBytes, CancellationToken cancellationToken)
    {
        return ReleaseBaseUrl.Resolve(variables).Bind(releaseBase =>
        {
            using var deadline = new TransferDeadline(limit: deadlines.Checksums, runToken: cancellationToken);
            Uri url = UrlFor(releaseBase, target, ChecksumsFileName);
            string missingMessage = MissingReleaseMessage(releaseBase, target);
            Result<string> text = Fetch(releaseBase, url, redirects: 0, deadline.Token).Bind(response =>
                Consume(response, current => WhenSuccessful(current, missingMessage, () =>
                    ReleaseTransfers.ReadText(current, maxBytes, deadline.Token))));
            return deadline.Apply(text);
        });
    }

    /// <summary>
    /// Downloads one archive of a release to a new temporary file, and computes its digest while the bytes are written.
    /// </summary>
    /// <param name="target">The release that holds the archive.</param>
    /// <param name="fileName">The archive name.</param>
    /// <param name="maxBytes">The largest archive that is accepted.</param>
    /// <param name="progress">Receives the progress of the download.</param>
    /// <param name="cancellationToken">Stops the download when the user cancels it.</param>
    /// <returns>The downloaded archive, or a failure. A failure leaves no file behind.</returns>
    public Result<DownloadedArchive> DownloadArchive(
        ReleaseTarget target,
        string fileName,
        long maxBytes,
        IProgressReporter progress,
        CancellationToken cancellationToken)
    {
        return ReleaseBaseUrl.Resolve(variables).Bind(releaseBase =>
        {
            using var deadline = new TransferDeadline(limit: deadlines.Archive, runToken: cancellationToken);
            Uri url = UrlFor(releaseBase, target, fileName);
            string missingMessage = $"Release {target.Version} has no archive named {fileName}.";
            Result<DownloadedArchive> archive = Fetch(releaseBase, url, redirects: 0, deadline.Token).Bind(response =>
                Consume(response, current => WhenSuccessful(current, missingMessage, () =>
                    ReleaseTransfers.SaveDownload(current, maxBytes, temporaryDirectory, progress, deadline.Token))));
            return deadline.Apply(archive);
        });
    }

    private Result<HttpResponseMessage> Fetch(ReleaseBase releaseBase, Uri url, int redirects, CancellationToken cancellationToken)
    {
        return Send(url, cancellationToken).Bind(response =>
        {
            if (!IsRedirect(response.StatusCode))
            {
                return Result.Success(response);
            }

            return FollowRedirect(response, url, releaseBase, redirects, cancellationToken);
        });
    }

    private Result<HttpResponseMessage> FollowRedirect(
        HttpResponseMessage response,
        Uri current,
        ReleaseBase releaseBase,
        int redirects,
        CancellationToken cancellationToken)
    {
        Uri? next = ReadLocation(response, current);
        response.Dispose();
        if (redirects >= MaxRedirects)
        {
            return Result.Failure<HttpResponseMessage>(Unreachable("The release server sent too many redirects (more than 5)."));
        }

        if (next is null || !RedirectPolicy.IsAllowed(next, releaseBase))
        {
            return Result.Failure<HttpResponseMessage>(Unreachable("A redirect to an address that is not allowed was refused."));
        }

        return Fetch(releaseBase, next, redirects + 1, cancellationToken);
    }

    private Result<HttpResponseMessage> Send(Uri url, CancellationToken cancellationToken)
    {
        var failure = new BoundaryFailure(ErrorCode.UpdateFeedUnreachable, url.GetLeftPart(UriPartial.Path), FileDescription);
        Result<HttpResponseMessage> sent = BoundaryGuard.Run(failure, () => SendRequest(url, cancellationToken));
        if (sent.IsFailure && cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<HttpResponseMessage>(ReleaseTransfers.Cancelled());
        }

        return sent;
    }

    private HttpResponseMessage SendRequest(Uri url, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(userAgent);
        return client.Send(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    /// <summary>
    /// Releases the HTTP client that the feed uses.
    /// </summary>
    public void Dispose()
    {
        client.Dispose();
    }

    /// <summary>
    /// Runs the read only when the server answered with a success status. Any other status becomes a failure that names the
    /// status code and never echoes the body.
    /// </summary>
    private static Result<T> WhenSuccessful<T>(HttpResponseMessage response, string missingMessage, Func<Result<T>> read)
    {
        if (response.IsSuccessStatusCode)
        {
            return read();
        }

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return Result.Failure<T>(new Error(Code: ErrorCode.UpdateAssetMissing, Message: missingMessage, Path: null));
        }

        return Result.Failure<T>(Unreachable($"The release server answered with HTTP {(int)response.StatusCode}."));
    }

    private static Result<T> Consume<T>(HttpResponseMessage response, Func<HttpResponseMessage, Result<T>> read)
    {
        using (response)
        {
            return read(response);
        }
    }

    private static Uri? ReadLocation(HttpResponseMessage response, Uri current)
    {
        Uri? location = response.Headers.Location;
        if (location is null)
        {
            return null;
        }

        if (location.IsAbsoluteUri)
        {
            return location;
        }

        return Uri.TryCreate(current, location, out Uri? absolute) ? absolute : null;
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
    }

    private static Uri UrlFor(ReleaseBase releaseBase, ReleaseTarget target, string fileName)
    {
        string root = releaseBase.Root.ToString().TrimEnd('/');
        string path = target.Version is null
            ? $"{root}/latest/download/{fileName}"
            : $"{root}/download/v{target.Version}/{fileName}";
        return new Uri(path);
    }

    private static string MissingReleaseMessage(ReleaseBase releaseBase, ReleaseTarget target)
    {
        return target.Version is null
            ? $"No stable release was found at {releaseBase.Root.Host}. Check the release page, or the {ReleaseBaseUrl.VariableName} variable."
            : $"Release {target.Version} was not found at {releaseBase.Root.Host}.";
    }

    private static Error Unreachable(string message)
    {
        return new Error(Code: ErrorCode.UpdateFeedUnreachable, Message: message, Path: null);
    }
}

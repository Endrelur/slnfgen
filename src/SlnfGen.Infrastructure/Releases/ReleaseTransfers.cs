using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.Security.Cryptography;
using System.Text;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Reads the body of a release response and saves a download to a file. Each read stops at its size limit and at the
/// cancellation of the run, and a download that fails leaves no file behind.
/// </summary>
internal static class ReleaseTransfers
{
    private const int CopyBufferBytes = 81920;
    private const int ProgressSteps = 100;
    private const long Mebibyte = 1024L * 1024L;
    private const string FileDescription = "Release file";
    private const string DownloadDescription = "Download";
    private const string ProgressPhase = "Downloading";
    private const string CancelledMessage = "Cancelled";

    /// <summary>
    /// Reads a response body as UTF-8 text, refusing it when it is larger than the limit.
    /// </summary>
    /// <param name="response">The response whose body is read.</param>
    /// <param name="maxBytes">The largest body that is accepted.</param>
    /// <param name="readTimeout">The longest wait for the next piece of the body. A stalled body fails after this time.</param>
    /// <param name="cancellationToken">Stops the read when the user cancels it.</param>
    /// <returns>The text, or a failure.</returns>
    public static Result<string> ReadText(
        HttpResponseMessage response,
        long maxBytes,
        TimeSpan readTimeout,
        CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength is long declared && declared > maxBytes)
        {
            return Result.Failure<string>(TooLarge("The file", maxBytes));
        }

        var failure = new BoundaryFailure(ErrorCode.UpdateFeedUnreachable, FileDescription, FileDescription);
        return Guarded(failure, () => ReadBounded(response, maxBytes, readTimeout, cancellationToken), cancellationToken)
            .Bind(bytes => bytes.Map(content => Encoding.UTF8.GetString(content)));
    }

    /// <summary>
    /// Saves a response body to a new temporary file in a folder, and computes its SHA-256 digest while the bytes are written.
    /// </summary>
    /// <param name="response">The response whose body is saved.</param>
    /// <param name="maxBytes">The largest body that is accepted.</param>
    /// <param name="readTimeout">The longest wait for the next piece of the body. A stalled body fails after this time.</param>
    /// <param name="temporaryDirectory">The folder that receives the file.</param>
    /// <param name="progress">Receives the progress: percent steps when the size is known, otherwise one step.</param>
    /// <param name="cancellationToken">Stops the download when the user cancels it.</param>
    /// <returns>The downloaded archive, which owns the file, or a failure with no file left behind.</returns>
    public static Result<DownloadedArchive> SaveDownload(
        HttpResponseMessage response,
        long maxBytes,
        TimeSpan readTimeout,
        string temporaryDirectory,
        IProgressReporter progress,
        CancellationToken cancellationToken)
    {
        long? declared = response.Content.Headers.ContentLength;
        if (declared is long length && length > maxBytes)
        {
            return Result.Failure<DownloadedArchive>(TooLarge("The archive", maxBytes));
        }

        string path = Path.Combine(temporaryDirectory, $"slnfgen-download-{Guid.NewGuid():N}.tmp");
        var failure = new BoundaryFailure(ErrorCode.UpdateFeedUnreachable, path, DownloadDescription);
        int steps = declared is > 0 ? ProgressSteps : 1;
        progress.Start(ProgressPhase, steps);
        Result<string> digest = Guarded(
                failure,
                () => CopyToFile(response, path, maxBytes, readTimeout, declared, progress, cancellationToken),
                cancellationToken)
            .Bind(inner => inner);
        progress.Complete();

        return digest.Match(
            onSuccess: sha256Hex => Result.Success(new DownloadedArchive(path, sha256Hex, () => DeleteFile(path))),
            onFailure: error =>
            {
                DeleteFile(path);
                return Result.Failure<DownloadedArchive>(error);
            });
    }

    /// <summary>
    /// Creates the error for a run that the user cancelled.
    /// </summary>
    /// <returns>A failure with the code <see cref="ErrorCode.Cancelled"/>.</returns>
    public static Error Cancelled()
    {
        return new Error(Code: ErrorCode.Cancelled, Message: CancelledMessage, Path: null);
    }

    /// <summary>
    /// Creates the error for a file that is larger than its limit.
    /// </summary>
    /// <param name="what">What the file is, such as <c>The archive</c>.</param>
    /// <param name="maxBytes">The limit in bytes.</param>
    /// <returns>The failure.</returns>
    public static Error TooLarge(string what, long maxBytes)
    {
        return new Error(
            Code: ErrorCode.UpdateFeedInvalid,
            Message: $"{what} from the release server is larger than the {maxBytes / Mebibyte} MiB limit.",
            Path: null);
    }

    /// <summary>
    /// Runs a step at the boundary. A failure while the user has cancelled is reported as the cancellation, not as the
    /// failure the interrupted read produced.
    /// </summary>
    private static Result<T> Guarded<T>(BoundaryFailure failure, Func<T?> operation, CancellationToken cancellationToken)
    {
        Result<T> outcome = BoundaryGuard.Run(failure, operation);
        if (outcome.IsFailure && cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<T>(Cancelled());
        }

        return outcome;
    }

    private static Result<byte[]> ReadBounded(
        HttpResponseMessage response,
        long maxBytes,
        TimeSpan readTimeout,
        CancellationToken cancellationToken)
    {
        using Stream source = response.Content.ReadAsStream(cancellationToken);
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[CopyBufferBytes];
        long total = 0;
        while (true)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Result.Failure<byte[]>(Cancelled());
            }

            int read = ReadChunk(source, chunk, readTimeout, cancellationToken);
            if (read == 0)
            {
                return Result.Success(buffer.ToArray());
            }

            total += read;
            if (total > maxBytes)
            {
                return Result.Failure<byte[]>(TooLarge("The file", maxBytes));
            }

            buffer.Write(chunk, 0, read);
        }
    }

    private static Result<string> CopyToFile(
        HttpResponseMessage response,
        string path,
        long maxBytes,
        TimeSpan readTimeout,
        long? declared,
        IProgressReporter progress,
        CancellationToken cancellationToken)
    {
        using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using Stream source = response.Content.ReadAsStream(cancellationToken);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] chunk = new byte[CopyBufferBytes];
        long total = 0;
        int advanced = 0;
        while (true)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Result.Failure<string>(Cancelled());
            }

            int read = ReadChunk(source, chunk, readTimeout, cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
            if (total > maxBytes)
            {
                return Result.Failure<string>(TooLarge("The archive", maxBytes));
            }

            file.Write(chunk, 0, read);
            hash.AppendData(chunk, 0, read);
            advanced = ReportProgress(progress, total, declared, advanced);
        }

        return Result.Success(Convert.ToHexStringLower(hash.GetHashAndReset()));
    }

    /// <summary>
    /// Reads the next piece of a body. The wait is limited to the read timeout, so that a stalled server cannot hold the run.
    /// </summary>
    private static int ReadChunk(Stream source, byte[] chunk, TimeSpan readTimeout, CancellationToken cancellationToken)
    {
        return ReadChunkAsync(source, chunk, readTimeout, cancellationToken).GetAwaiter().GetResult();
    }

    private static async Task<int> ReadChunkAsync(
        Stream source,
        byte[] chunk,
        TimeSpan readTimeout,
        CancellationToken cancellationToken)
    {
        using var waitLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waitLimit.CancelAfter(readTimeout);
        return await source.ReadAsync(chunk.AsMemory(), waitLimit.Token).ConfigureAwait(false);
    }

    private static int ReportProgress(IProgressReporter progress, long total, long? declared, int advanced)
    {
        if (declared is not > 0)
        {
            return advanced;
        }

        // A server that sends more than it declared cannot move the bar past its end.
        int percent = (int)Math.Min(ProgressSteps, total * ProgressSteps / declared.Value);
        for (int step = advanced; step < percent; step++)
        {
            progress.Advance();
        }

        return Math.Max(advanced, percent);
    }

    private static void DeleteFile(string path)
    {
        var failure = new BoundaryFailure(ErrorCode.UpdateFeedUnreachable, path, DownloadDescription);

        // A failed cleanup does not change the outcome: the caller already knows whether the download worked.
        _ = BoundaryGuard.RunAction(failure, () =>
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        });
    }
}

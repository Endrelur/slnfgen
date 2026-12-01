using SlnfGen.Contracts.Files;
using SlnfGen.Contracts.Releases;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Formats.Tar;
using System.IO.Compression;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Takes the slnfgen executable out of a release archive. Only the entry whose name is exactly the executable name is read.
/// Any entry with an unsafe path, any link, and a second executable make the whole archive invalid, and nothing is written
/// for it. The data that is read is limited, so that a crafted archive cannot fill the disk.
/// </summary>
internal sealed class ArchiveExtractor : IArchiveExtractor
{
    private const long OverheadBytes = 20L * 1024L * 1024L;
    private const long Mebibyte = 1024L * 1024L;
    private const string ZipExtension = "zip";
    private const string ArchiveDescription = "Archive";
    private const int UnixFileTypeMask = 0xF000;
    private const int UnixSymbolicLinkType = 0xA000;
    private const UnixFileMode ExecutableMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    /// <summary>
    /// Extracts the executable of a platform into a new file in the destination folder.
    /// </summary>
    /// <param name="archivePath">The archive file.</param>
    /// <param name="platform">The platform, which names the executable and the archive format.</param>
    /// <param name="destinationDirectory">The folder that receives the new file.</param>
    /// <param name="maxBytes">The largest uncompressed size of the executable.</param>
    /// <returns>The file with the executable, or a failure. A failure leaves no file behind.</returns>
    public Result<TemporaryFile> ExtractExecutable(
        string archivePath,
        ReleasePlatform platform,
        string destinationDirectory,
        long maxBytes)
    {
        string temporaryPath = Path.Combine(destinationDirectory, $".slnfgen-new-{Guid.NewGuid():N}.tmp");
        var failure = new BoundaryFailure(ErrorCode.UpdateArchiveInvalid, archivePath, ArchiveDescription);
        bool succeeded = false;
        try
        {
            Result<string> extracted = BoundaryGuard
                .Run(failure, () => ExtractInto(archivePath, platform, temporaryPath, maxBytes))
                .Bind(inner => inner);
            succeeded = extracted.IsSuccess;
            return extracted.Map(path => CreateTemporaryFile(path));
        }
        finally
        {
            // The finally also runs when an unexpected exception escapes, so a partial file never stays in the folder.
            if (!succeeded)
            {
                DeleteQuietly(temporaryPath);
            }
        }
    }

    private static Result<string> ExtractInto(
        string archivePath,
        ReleasePlatform platform,
        string temporaryPath,
        long maxBytes)
    {
        bool isZip = string.Equals(platform.ArchiveExtension, ZipExtension, StringComparison.Ordinal);
        Result copied = isZip
            ? ExtractFromZip(archivePath, platform.ExecutableName, temporaryPath, maxBytes)
            : ExtractFromTarGz(archivePath, platform.ExecutableName, temporaryPath, maxBytes);
        if (copied.TryGetError(out Error error))
        {
            return Result.Failure<string>(error);
        }

        return Result.Success(temporaryPath);
    }

    /// <summary>
    /// Wraps the extracted file so that disposing the result removes it, unless the replacement has already moved it.
    /// </summary>
    private static TemporaryFile CreateTemporaryFile(string path)
    {
        return new TemporaryFile(path, () => DeleteQuietly(path));
    }

    private static Result ExtractFromTarGz(string archivePath, string executableName, string temporaryPath, long maxBytes)
    {
        using FileStream archive = File.OpenRead(archivePath);
        using var gzip = new GZipStream(archive, CompressionMode.Decompress);
        using var budget = new LimitedReadStream(gzip, maxBytes + OverheadBytes);
        using var reader = new TarReader(budget);
        bool found = false;
        TarEntry? entry;
        while ((entry = reader.GetNextEntry(copyData: false)) is not null)
        {
            if (budget.LimitExceeded)
            {
                return Result.Failure(TooMuchData());
            }

            Result safe = CheckTarEntry(entry);
            if (safe.IsFailure)
            {
                return safe;
            }

            if (!IsExecutable(entry.Name, executableName, entry.EntryType))
            {
                continue;
            }

            if (found)
            {
                return Result.Failure(DuplicateExecutable(executableName));
            }

            found = true;

            // A zero-byte member has no data stream in the tar reader. It is copied as empty, and CopyEntry refuses it.
            Result copy = CopyEntry(entry.DataStream ?? Stream.Null, temporaryPath, maxBytes);
            if (copy.IsFailure)
            {
                return copy;
            }
        }

        if (budget.LimitExceeded)
        {
            return Result.Failure(TooMuchData());
        }

        return found ? Result.Success() : Result.Failure(MissingExecutable(executableName));
    }

    private static Result ExtractFromZip(string archivePath, string executableName, string temporaryPath, long maxBytes)
    {
        using FileStream archive = File.OpenRead(archivePath);
        using var zip = new ZipArchive(archive, ZipArchiveMode.Read);
        ZipArchiveEntry? executable = null;
        foreach (ZipArchiveEntry entry in zip.Entries)
        {
            if (!IsSafeName(entry.FullName))
            {
                return Result.Failure(UnsafeEntry());
            }

            if (IsSymbolicLink(entry))
            {
                return Result.Failure(LinkEntry());
            }

            if (!string.Equals(entry.FullName, executableName, StringComparison.Ordinal))
            {
                continue;
            }

            if (executable is not null)
            {
                return Result.Failure(DuplicateExecutable(executableName));
            }

            executable = entry;
        }

        if (executable is null)
        {
            return Result.Failure(MissingExecutable(executableName));
        }

        using Stream data = executable.Open();
        return CopyEntry(data, temporaryPath, maxBytes);
    }

    private static Result CheckTarEntry(TarEntry entry)
    {
        if (entry.EntryType is TarEntryType.SymbolicLink or TarEntryType.HardLink)
        {
            return Result.Failure(LinkEntry());
        }

        return IsSafeName(entry.Name) ? Result.Success() : Result.Failure(UnsafeEntry());
    }

    /// <summary>
    /// Tells a symbolic link in a zip archive. The archiver stores the Unix mode of the file in the high 16 bits of the
    /// external attributes. An archive made on Windows stores no mode, so its entries are never links.
    /// </summary>
    private static bool IsSymbolicLink(ZipArchiveEntry entry)
    {
        int unixMode = entry.ExternalAttributes >> 16;
        return (unixMode & UnixFileTypeMask) == UnixSymbolicLinkType;
    }

    private static bool IsExecutable(string entryName, string executableName, TarEntryType type)
    {
        bool isRegularFile = type is TarEntryType.RegularFile or TarEntryType.V7RegularFile;
        return isRegularFile && string.Equals(entryName, executableName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Refuses names that could leave the destination folder: rooted names, drive letters, and any <c>..</c> segment.
    /// </summary>
    private static bool IsSafeName(string name)
    {
        if (name.Length == 0 || name[0] is '/' or '\\' || name.Contains(':', StringComparison.Ordinal)
            || name.Contains('\0', StringComparison.Ordinal))
        {
            return false;
        }

        return !name.Split('/', '\\').Any(segment => string.Equals(segment, "..", StringComparison.Ordinal));
    }

    private static Result CopyEntry(Stream data, string temporaryPath, long maxBytes)
    {
        using var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var limited = new LimitedReadStream(data, maxBytes);
        limited.CopyTo(output);
        if (limited.LimitExceeded)
        {
            return Result.Failure(ExecutableTooLarge(maxBytes));
        }

        if (output.Length == 0)
        {
            return Result.Failure(EmptyExecutable());
        }

        MarkExecutable(temporaryPath);
        return Result.Success();
    }

    // The file is created with the default permissions, so it is made executable here: the probe runs it, and the
    // replacement copies these permissions to the installed file. Windows has no such mode; a file there runs by its content.
    private static void MarkExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, ExecutableMode);
        }
    }

    private static Error LinkEntry()
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: "The archive contains a link, which slnfgen does not accept.",
            Path: null);
    }

    private static Error UnsafeEntry()
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: "The archive contains an entry with an unsafe path, so it was refused.",
            Path: null);
    }

    private static Error DuplicateExecutable(string executableName)
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: $"The archive holds more than one {executableName} file.",
            Path: null);
    }

    private static Error MissingExecutable(string executableName)
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: $"The archive has no {executableName} file at its top level.",
            Path: null);
    }

    private static Error ExecutableTooLarge(long maxBytes)
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: $"The executable in the archive is larger than the {maxBytes / Mebibyte} MiB limit.",
            Path: null);
    }

    private static Error EmptyExecutable()
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: "The archive is damaged: the executable in the archive is empty, so it was refused.",
            Path: null);
    }

    private static Error TooMuchData()
    {
        return new Error(
            Code: ErrorCode.UpdateArchiveInvalid,
            Message: "The archive holds more uncompressed data than slnfgen accepts.",
            Path: null);
    }

    private static void DeleteQuietly(string path)
    {
        var failure = new BoundaryFailure(ErrorCode.UpdateArchiveInvalid, path, ArchiveDescription);

        // A failed cleanup does not change the outcome: the caller already has the failure that the cleanup follows.
        _ = BoundaryGuard.RunAction(failure, () =>
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        });
    }
}

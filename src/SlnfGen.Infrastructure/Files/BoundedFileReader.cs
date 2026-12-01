using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Reads an input file only after checking that it is a regular file no larger than its limit. A device, a named pipe or
/// a folder is refused before it is opened, because opening a pipe waits for a writer and a device can be read without
/// end. A file above the limit is refused with an error that names the path and the limit.
/// </summary>
internal static class BoundedFileReader
{
    private const int ReadBufferBytes = 4096;
    private const long OneMegabyte = 1024 * 1024;

    /// <summary>
    /// Checks a file, then runs a read on it.
    /// </summary>
    /// <typeparam name="T">The type that the read produces.</typeparam>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="limitBytes">The largest size that the file may have.</param>
    /// <param name="failure">Describes the file and the code to report when the check or the read fails.</param>
    /// <param name="read">Reads the stream to its end. It is only given a regular file no larger than the limit.</param>
    /// <returns>The value of the read, or the failure that names the path and the reason.</returns>
    public static Result<T> Read<T>(string fullPath, long limitBytes, BoundaryFailure failure, Func<Stream, T?> read)
    {
        return FileShapeProbe.Describe(fullPath, failure)
            .Bind(shape => RequireRegularWithin(shape, limitBytes, failure))
            .Bind(_ => OpenAndRead(fullPath, limitBytes, failure, read));
    }

    /// <summary>
    /// Reads a text file, honouring a byte order mark as <see cref="File.ReadAllText(string)"/> does.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="limitBytes">The largest size that the file may have.</param>
    /// <param name="failure">Describes the file and the code to report when the read fails.</param>
    /// <returns>The text of the file, or the failure.</returns>
    public static Result<string> ReadText(string fullPath, long limitBytes, BoundaryFailure failure)
    {
        return Read<string>(fullPath, limitBytes, failure, ReadAllText);
    }

    /// <summary>
    /// Reads the bytes of a file.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="limitBytes">The largest size that the file may have.</param>
    /// <param name="failure">Describes the file and the code to report when the read fails.</param>
    /// <returns>The bytes of the file, or the failure.</returns>
    public static Result<byte[]> ReadBytes(string fullPath, long limitBytes, BoundaryFailure failure)
    {
        return Read<byte[]>(fullPath, limitBytes, failure, ReadAllBytes);
    }

    /// <summary>
    /// Runs a read on a stream, with the same size rule that <see cref="Read{T}"/> applies to a file. The stream is read
    /// only up to the limit plus one byte.
    /// </summary>
    /// <typeparam name="T">The type that the read produces.</typeparam>
    /// <param name="source">The stream to read, from its start.</param>
    /// <param name="limitBytes">The largest number of bytes that the read may accept.</param>
    /// <param name="failure">Describes the file and the code to report when the read fails.</param>
    /// <param name="read">Reads the stream to its end.</param>
    /// <returns>The value of the read, or the failure that names the path and the limit.</returns>
    internal static Result<T> ReadWithin<T>(
        Stream source,
        long limitBytes,
        BoundaryFailure failure,
        Func<Stream, T?> read)
    {
        using LimitedReadStream limited = new(source, limitBytes);
        Result<T> value = BoundaryGuard.Run(failure, () => read(limited));

        // A file that grew past the limit is cut off at one byte over it, so the read may have failed on the cut text.
        // The size is the reason, so it is reported before the read's own result.
        if (limited.LimitExceeded)
        {
            return failure.Fail<T>($"grew past {LimitText(limitBytes)} while it was read.");
        }

        return value;
    }

    private static Result<FileShape> RequireRegularWithin(FileShape shape, long limitBytes, BoundaryFailure failure)
    {
        if (shape.Kind != FileKind.Regular)
        {
            return failure.Fail<FileShape>($"is not a regular file: it is {DescriptionOf(shape.Kind)}.");
        }

        if (shape.Length > limitBytes)
        {
            return failure.Fail<FileShape>($"is {shape.Length} bytes, which is larger than {LimitText(limitBytes)}.");
        }

        return Result.Success(shape);
    }

    private static Result<T> OpenAndRead<T>(
        string fullPath,
        long limitBytes,
        BoundaryFailure failure,
        Func<Stream, T?> read)
    {
        Result<FileStream> opened = BoundaryGuard.Run(failure, () => new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            ReadBufferBytes,
            FileOptions.SequentialScan));
        if (!opened.TryGetValue(out FileStream? stream))
        {
            opened.TryGetError(out Error openError);
            return Result.Failure<T>(openError);
        }

        using (stream)
        {
            return ReadWithin(stream, limitBytes, failure, read);
        }
    }

    private static string LimitText(long limitBytes)
    {
        return $"the limit of {limitBytes / OneMegabyte} MB ({limitBytes} bytes)";
    }

    /// <summary>
    /// Reads a stream to its end as text, honouring a byte order mark.
    /// </summary>
    /// <param name="stream">The stream to read.</param>
    /// <returns>The text.</returns>
    internal static string ReadAllText(Stream stream)
    {
        using StreamReader reader = new(stream, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// Reads a stream to its end as bytes.
    /// </summary>
    /// <param name="stream">The stream to read.</param>
    /// <returns>The bytes.</returns>
    internal static byte[] ReadAllBytes(Stream stream)
    {
        using MemoryStream buffer = new();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static string DescriptionOf(FileKind kind)
    {
        return kind switch
        {
            FileKind.Directory => "a folder",
            FileKind.Device => "a device",
            FileKind.Pipe => "a named pipe",
            FileKind.Socket => "a socket",
            _ => "a special file",
        };
    }
}

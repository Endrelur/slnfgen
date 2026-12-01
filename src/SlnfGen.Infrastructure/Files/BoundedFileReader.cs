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
            .Bind(_ => OpenAndRead(fullPath, failure, read));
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

    private static Result<FileShape> RequireRegularWithin(FileShape shape, long limitBytes, BoundaryFailure failure)
    {
        if (shape.Kind != FileKind.Regular)
        {
            return failure.Fail<FileShape>($"is not a regular file: it is {DescriptionOf(shape.Kind)}.");
        }

        if (shape.Length > limitBytes)
        {
            return failure.Fail<FileShape>(
                $"is {shape.Length} bytes, which is larger than the limit of {limitBytes / OneMegabyte} MB "
                + $"({limitBytes} bytes).");
        }

        return Result.Success(shape);
    }

    private static Result<T> OpenAndRead<T>(string fullPath, BoundaryFailure failure, Func<Stream, T?> read)
    {
        return BoundaryGuard.Run(failure, () =>
        {
            using FileStream stream = new(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                ReadBufferBytes,
                FileOptions.SequentialScan);
            return read(stream);
        });
    }

    private static string ReadAllText(Stream stream)
    {
        using StreamReader reader = new(stream, detectEncodingFromByteOrderMarks: true);
        return reader.ReadToEnd();
    }

    private static byte[] ReadAllBytes(Stream stream)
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

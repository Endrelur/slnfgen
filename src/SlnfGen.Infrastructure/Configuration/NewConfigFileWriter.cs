using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using System.Text;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Creates a text file that must not exist yet, creating its folders first. Creating the file with exclusive access
/// means a file that appears between the check and the write is never overwritten.
/// </summary>
internal static class NewConfigFileWriter
{
    private const string ConfigDescription = "Config file";
    private static readonly UTF8Encoding Utf8WithoutByteOrderMark = new(encoderShouldEmitUTF8Identifier: false);

    /// <summary>
    /// Writes a new file with the given text as UTF-8 without a byte order mark.
    /// </summary>
    /// <param name="fullPath">The full path of the file to create.</param>
    /// <param name="text">The text to write.</param>
    /// <returns>Success, or a failure when the file exists or cannot be created.</returns>
    public static Result Write(string fullPath, string text)
    {
        if (File.Exists(fullPath))
        {
            return Result.Failure(new Error(
                Code: ErrorCode.InvalidArgument,
                Message: $"Config file '{fullPath}' already exists. Choose another file name for the new config.",
                Path: fullPath));
        }

        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, fullPath, ConfigDescription);
        string directory = Path.GetDirectoryName(fullPath)!;
        return BoundaryGuard.RunAction(failure, () => Directory.CreateDirectory(directory))
            .Bind(() => BoundaryGuard.RunAction(failure, () => CreateAndWrite(fullPath, text)));
    }

    private static void CreateAndWrite(string fullPath, string text)
    {
        using FileStream stream = new(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using StreamWriter writer = new(stream, Utf8WithoutByteOrderMark);
        writer.Write(text);
    }
}

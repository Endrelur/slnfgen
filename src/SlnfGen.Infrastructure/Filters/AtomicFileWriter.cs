using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Replaces a file by writing its new content to a temporary file in the same folder and then moving it over the
/// target. A reader sees either the old content or the new content, never a partly written file.
/// </summary>
internal static class AtomicFileWriter
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Replaces the target file with the given content.
    /// </summary>
    /// <param name="targetPath">The full path of the file to replace. Its folder must exist.</param>
    /// <param name="content">The bytes to write.</param>
    /// <returns>Success, or a failure that names the target. The temporary file is removed on failure.</returns>
    public static Result Replace(string targetPath, byte[] content)
    {
        string temporaryPath = TemporaryPathBeside(targetPath);
        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, targetPath, FileDescription);
        Result written = BoundaryGuard.RunAction(failure, () =>
        {
            File.WriteAllBytes(temporaryPath, content);
            File.Move(temporaryPath, targetPath, overwrite: true);
        });

        if (written.IsFailure)
        {
            DeleteTemporaryFile(temporaryPath);
        }

        return written;
    }

    private static string TemporaryPathBeside(string targetPath)
    {
        string directory = Path.GetDirectoryName(targetPath)!;
        string fileName = $"{Path.GetFileName(targetPath)}.{Path.GetRandomFileName()}.tmp";
        return Path.Combine(directory, fileName);
    }

    private static void DeleteTemporaryFile(string temporaryPath)
    {
        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, temporaryPath, FileDescription);

        // A failed cleanup must not replace the error that caused it. The original failure is what the user needs.
        _ = BoundaryGuard.RunAction(failure, () => File.Delete(temporaryPath));
    }
}

using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Refuses a filter path that is taken by something other than a regular file. A device, a named pipe or a folder is
/// neither read as a filter nor replaced by one, so the run fails with the output error instead. A missing path is fine,
/// because the file is created there.
/// </summary>
internal static class FilterTargetGuard
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Checks the path of a filter file before it is read or replaced.
    /// </summary>
    /// <param name="fullPath">The full path of the filter file.</param>
    /// <returns>Success when the path is missing or names a regular file, otherwise an output failure that names the path.</returns>
    public static Result RequireRegularOrMissing(string fullPath)
    {
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            return Result.Success();
        }

        BoundaryFailure failure = new(ErrorCode.OutputWriteFailed, fullPath, FileDescription);
        Result<FileShape> shape = FileShapeProbe.Describe(fullPath, failure);
        if (!shape.TryGetValue(out FileShape? described))
        {
            shape.TryGetError(out Error probeError);
            return Result.Failure(probeError);
        }

        if (described.Kind == FileKind.Regular)
        {
            return Result.Success();
        }

        return Result.Failure(new Error(
            Code: ErrorCode.OutputWriteFailed,
            Message: $"Filter file '{fullPath}' is {FileKindDescription.Of(described.Kind)}, not a regular file. "
                + "slnfgen never reads or replaces it. Choose another output path.",
            Path: fullPath));
    }
}

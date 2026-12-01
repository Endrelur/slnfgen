using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Text.Json.Nodes;

namespace SlnfGen.Infrastructure.Filters;

/// <summary>
/// Reads an existing filter file from disk. A missing file and a file that is not a filter are different failures, so
/// the caller can treat the first as normal and report the second.
/// </summary>
internal static class SlnfFileReader
{
    private const string FileDescription = "Filter file";

    /// <summary>
    /// Reads and parses the filter file at a full path.
    /// </summary>
    /// <param name="fullPath">The full path of the filter file.</param>
    /// <returns>The filter, or a not-found, unreadable or output failure. The output failure is for a path that is not a
    /// regular file.</returns>
    public static Result<SolutionFilter> Read(string fullPath)
    {
        Result targetCheck = FilterTargetGuard.RequireRegularOrMissing(fullPath);
        if (targetCheck.IsFailure)
        {
            targetCheck.TryGetError(out Error targetError);
            return Result.Failure<SolutionFilter>(targetError);
        }

        if (!File.Exists(fullPath))
        {
            return Result.Failure<SolutionFilter>(new Error(
                Code: ErrorCode.FilterNotFound,
                Message: $"Filter file '{fullPath}' does not exist.",
                Path: fullPath));
        }

        BoundaryFailure failure = new(ErrorCode.FilterUnreadable, fullPath, FileDescription);
        return BoundedFileReader.ReadText(fullPath, FileSizeLimits.ConfigAndFilterBytes, failure)
            .Bind(text => BoundaryGuard.Run(failure, () => JsonNode.Parse(text)))
            .Bind(root => SlnfDocumentFormat.Parse(root, fullPath));
    }
}

using Microsoft.VisualStudio.SolutionPersistence;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Chooses the parser for a solution file from its extension, so that an unsupported file is reported before any
/// parsing starts.
/// </summary>
internal static class SolutionSerializerSelector
{
    private const string SlnExtension = ".sln";
    private const string SlnxExtension = ".slnx";

    /// <summary>
    /// Chooses the parser for the solution at a path.
    /// </summary>
    /// <param name="fullPath">The full path of the solution file.</param>
    /// <returns>The parser for the extension, or a failure when the extension is neither <c>.sln</c> nor <c>.slnx</c>.</returns>
    public static Result<ISolutionSerializer> For(string fullPath)
    {
        string extension = Path.GetExtension(fullPath);
        if (string.Equals(extension, SlnExtension, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success<ISolutionSerializer>(SolutionSerializers.SlnFileV12);
        }

        if (string.Equals(extension, SlnxExtension, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success<ISolutionSerializer>(SolutionSerializers.SlnXml);
        }

        return Result.Failure<ISolutionSerializer>(new Error(
            Code: ErrorCode.SolutionUnreadable,
            Message: $"Solution file '{fullPath}' must end in {SlnExtension} or {SlnxExtension}.",
            Path: fullPath));
    }
}

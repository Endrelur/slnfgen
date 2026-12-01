using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Opens a solution file with the parser that matches its extension. The file is opened by slnfgen through the file
/// guard and the parser reads the stream, so a device or a pipe is refused before the parser sees it. It is the only code
/// that talks to the solution library.
/// </summary>
internal static class SolutionDocumentOpener
{
    private const string SolutionDescription = "Solution file";
    private const string SlnExtension = ".sln";
    private const string SlnxExtension = ".slnx";

    /// <summary>
    /// Parses the solution at a full path.
    /// </summary>
    /// <param name="fullPath">The full path of an existing solution file.</param>
    /// <returns>The parsed solution as the library models it, or a failure when the extension or the content is not supported.</returns>
    public static Result<LibrarySolution> Open(string fullPath)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, fullPath, SolutionDescription);
        if (IsExtension(fullPath, SlnExtension))
        {
            return BoundedFileReader.Read(fullPath, FileSizeLimits.SolutionAndProjectBytes, failure, OpenSlnStream);
        }

        if (IsExtension(fullPath, SlnxExtension))
        {
            return BoundedFileReader.Read(fullPath, FileSizeLimits.SolutionAndProjectBytes, failure, OpenSlnxStream);
        }

        return failure.Fail<LibrarySolution>($"must end in {SlnExtension} or {SlnxExtension}.");
    }

    private static bool IsExtension(string fullPath, string extension)
    {
        return string.Equals(Path.GetExtension(fullPath), extension, StringComparison.OrdinalIgnoreCase);
    }

    // The library exposes only an async open. The reader runs in a synchronous pipeline, so it blocks here, at the one
    // place that talks to the library, and nowhere else.
    private static LibrarySolution OpenSlnStream(Stream stream)
    {
        return SolutionSerializers.SlnFileV12.OpenAsync(stream, CancellationToken.None).GetAwaiter().GetResult();
    }

    private static LibrarySolution OpenSlnxStream(Stream stream)
    {
        return SolutionSerializers.SlnXml.OpenAsync(stream, CancellationToken.None).GetAwaiter().GetResult();
    }
}

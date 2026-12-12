using Microsoft.VisualStudio.SolutionPersistence.Serializer;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Reads the projects of a <c>.sln</c> file with the solution library. The file is opened by slnfgen through the file guard
/// and the library reads the stream, so a device or a pipe is refused before the library sees it. It is the only code that
/// talks to the solution library. A <c>.slnx</c> file is read by SlnxProjectReader instead.
/// </summary>
internal static class SolutionDocumentOpener
{
    private const string SolutionDescription = "Solution file";

    /// <summary>
    /// Reads the entries of a <c>.sln</c> file at a full path, as the library gives them.
    /// </summary>
    /// <param name="fullPath">The full path of an existing <c>.sln</c> file.</param>
    /// <returns>The entries in the order the library reports them, or a failure when the content is not a solution the
    /// library can read.</returns>
    public static Result<IReadOnlyList<SolutionEntry>> ReadSlnEntries(string fullPath)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, fullPath, SolutionDescription);
        return BoundedFileReader.Read<IReadOnlyList<SolutionEntry>>(
            fullPath,
            FileSizeLimits.SolutionAndProjectBytes,
            failure,
            ReadSlnStream);
    }

    // The library exposes only an async open. The reader runs in a synchronous pipeline, so it blocks here, at the one
    // place that talks to the library, and nowhere else.
    private static IReadOnlyList<SolutionEntry> ReadSlnStream(Stream stream)
    {
        LibrarySolution library = SolutionSerializers.SlnFileV12.OpenAsync(stream, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
        return library.SolutionProjects
            .Select(project => new SolutionEntry(Path: project.FilePath, Name: project.DisplayName))
            .ToList();
    }
}

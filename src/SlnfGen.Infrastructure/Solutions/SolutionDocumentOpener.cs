using Microsoft.VisualStudio.SolutionPersistence;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Opens a solution file with the parser that matches its extension, and turns any parse failure into a
/// <see cref="ErrorCode.SolutionUnreadable"/> failure. It is the only code that talks to the solution library.
/// </summary>
internal static class SolutionDocumentOpener
{
    private const string SolutionDescription = "Solution file";

    /// <summary>
    /// Parses the solution at a full path.
    /// </summary>
    /// <param name="fullPath">The full path of an existing solution file.</param>
    /// <returns>The parsed solution as the library models it, or a failure when the extension or the content is not supported.</returns>
    public static Result<LibrarySolution> Open(string fullPath)
    {
        return SolutionSerializerSelector.For(fullPath).Bind(serializer => OpenWith(serializer, fullPath));
    }

    private static Result<LibrarySolution> OpenWith(ISolutionSerializer serializer, string fullPath)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, fullPath, SolutionDescription);

        // The library exposes only an async open. The reader runs in a synchronous pipeline, so it blocks here,
        // at the one place that talks to the library, and nowhere else.
        return BoundaryGuard.Run(failure, () =>
            serializer.OpenAsync(fullPath, CancellationToken.None).GetAwaiter().GetResult());
    }
}

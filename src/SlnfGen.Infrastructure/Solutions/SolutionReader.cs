using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using LibrarySolution = Microsoft.VisualStudio.SolutionPersistence.Model.SolutionModel;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Reads a <c>.sln</c> or <c>.slnx</c> file and returns the projects it lists, so that generation works from the same
/// project list that Visual Studio shows.
/// </summary>
internal sealed class SolutionReader : ISolutionReader
{
    /// <summary>
    /// Reads the solution at a path.
    /// </summary>
    /// <param name="solutionPath">The path of a <c>.sln</c> or <c>.slnx</c> file.</param>
    /// <returns>The solution model, or a failure when the file is missing or cannot be parsed.</returns>
    public Result<SolutionModel> Read(string solutionPath)
    {
        Result<string> fullPath = FullPathOf(solutionPath);
        return fullPath.Bind(ReadFullPath);
    }

    private static Result<string> FullPathOf(string solutionPath)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, solutionPath, "Solution file");
        return BoundaryGuard.Run(failure, () => Path.GetFullPath(solutionPath));
    }

    private static Result<SolutionModel> ReadFullPath(string fullPath)
    {
        if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
        {
            return Result.Failure<SolutionModel>(new Error(
                Code: ErrorCode.SolutionNotFound,
                Message: $"Solution file '{fullPath}' does not exist. Check the 'solution' path in the configuration.",
                Path: fullPath));
        }

        return SolutionDocumentOpener.Open(fullPath).Map(library => ModelOf(fullPath, library));
    }

    private static SolutionModel ModelOf(string fullPath, LibrarySolution library)
    {
        string solutionDirectory = Path.GetDirectoryName(fullPath)!;
        return new SolutionModel(
            FullPath: fullPath,
            Directory: solutionDirectory,
            Projects: SolutionProjectList.From(library, solutionDirectory));
    }
}

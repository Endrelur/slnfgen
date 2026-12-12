using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Reads a <c>.sln</c> or <c>.slnx</c> file and returns the projects it lists, so that generation works from the same
/// project list that Visual Studio shows. A <c>.slnx</c> file is read by slnfgen's own reader, and a <c>.sln</c> file by the
/// solution library.
/// </summary>
internal sealed class SolutionReader : ISolutionReader
{
    private const string SlnExtension = ".sln";
    private const string SlnxExtension = ".slnx";
    private const string SolutionDescription = "Solution file";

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
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, solutionPath, SolutionDescription);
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

        return EntriesOf(fullPath).Map(entries => ModelOf(fullPath, entries));
    }

    private static Result<IReadOnlyList<SolutionEntry>> EntriesOf(string fullPath)
    {
        if (IsExtension(fullPath, SlnExtension))
        {
            return SolutionDocumentOpener.ReadSlnEntries(fullPath);
        }

        if (IsExtension(fullPath, SlnxExtension))
        {
            return SlnxProjectReader.ReadFile(fullPath);
        }

        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, fullPath, SolutionDescription);
        return failure.Fail<IReadOnlyList<SolutionEntry>>($"must end in {SlnExtension} or {SlnxExtension}.");
    }

    private static bool IsExtension(string fullPath, string extension)
    {
        return string.Equals(Path.GetExtension(fullPath), extension, StringComparison.OrdinalIgnoreCase);
    }

    private static SolutionModel ModelOf(string fullPath, IReadOnlyList<SolutionEntry> entries)
    {
        string solutionDirectory = Path.GetDirectoryName(fullPath)!;
        return new SolutionModel(
            FullPath: fullPath,
            Directory: solutionDirectory,
            Projects: SolutionProjectList.From(entries, solutionDirectory),
            WebSites: SolutionProjectList.WebSitesOf(entries));
    }
}

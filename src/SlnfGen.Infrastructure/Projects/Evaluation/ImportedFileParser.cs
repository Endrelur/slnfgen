using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Reads and parses an imported file within the size limit, and describes a failure by where the file is: inside the solution
/// folder with its reason, outside it with its path only.
/// </summary>
internal static class ImportedFileParser
{
    private const string ImportedFileDescription = "Imported file";

    /// <summary>
    /// Reads and parses an imported file.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="solutionFolder">The folder that holds the solution, or null when no solution is bound yet.</param>
    /// <param name="names">The name tables that the XML reader borrows.</param>
    /// <returns>The parsed file, or the failure that names the path and the reason it could not be read.</returns>
    public static Result<ProjectDocument> Read(string fullPath, string? solutionFolder, XmlNamePool names)
    {
        BoundaryFailure failure = solutionFolder is null
            ? new BoundaryFailure(ErrorCode.ProjectUnreadable, fullPath, ImportedFileDescription)
            : ImportPaths.FailureFor(fullPath, solutionFolder);
        Result<ProjectDocument> read = BoundedFileReader.Read(
            fullPath,
            FileSizeLimits.ImportedFileBytes,
            failure,
            stream => DocumentParser.Read(stream, fullPath, isProject: false, names: names));
        return solutionFolder is null ? read : ImportPaths.OnRealPlace(read, failure, solutionFolder);
    }
}

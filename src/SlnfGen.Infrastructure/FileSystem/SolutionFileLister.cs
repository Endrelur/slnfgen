using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.FileSystem;

/// <summary>
/// Lists the solution files that sit directly in a folder, for the commands that need to find the one solution a user
/// means.
/// </summary>
internal static class SolutionFileLister
{
    private const string FolderDescription = "Folder";
    private const string SolutionExtension = ".sln";
    private const string SolutionXmlExtension = ".slnx";

    /// <summary>
    /// Lists the solution files directly in a folder.
    /// </summary>
    /// <param name="directory">The full path of the folder to search.</param>
    /// <returns>The full paths of the <c>.sln</c> and <c>.slnx</c> files, sorted ordinally. Empty when the folder cannot be
    /// listed, because the query has no failure channel; the caller then reports that no solution was found.</returns>
    public static IReadOnlyList<string> ListIn(string directory)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionNotFound, directory, FolderDescription);
        Result<List<string>> found = BoundaryGuard.Run(failure, () => ListSolutions(directory));
        return found.TryGetValue(out List<string>? solutions) ? solutions : [];
    }

    private static List<string> ListSolutions(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return [];
        }

        return Directory.GetFiles(Path.GetFullPath(directory))
            .Where(IsSolutionFile)
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private static bool IsSolutionFile(string path)
    {
        string extension = Path.GetExtension(path);
        return string.Equals(extension, SolutionExtension, StringComparison.OrdinalIgnoreCase)
            || string.Equals(extension, SolutionXmlExtension, StringComparison.OrdinalIgnoreCase);
    }
}

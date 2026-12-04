using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Turns the paths that Import elements and folder searches name into full paths, so that two spellings of one file are one
/// file to the walk and to the cache.
/// </summary>
internal static class ImportPaths
{
    private const string ThisFileDirectory = "$(MSBuildThisFileDirectory)";
    private const string ImportedFileDescription = "Imported file";

    /// <summary>
    /// The comparer for full paths of imported files. Windows file names are case-insensitive, and Linux and macOS names are
    /// compared exactly, as MSBuild compares them on each system.
    /// </summary>
    public static readonly StringComparer Comparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    /// <summary>
    /// Gets the full path of a file, with its separators unified and its parent segments resolved.
    /// </summary>
    /// <param name="path">The path to normalise.</param>
    /// <returns>The full path, or null when the path cannot be a file path on this system.</returns>
    public static string? FullPath(string path)
    {
        var failure = new BoundaryFailure(ErrorCode.ProjectUnreadable, path, ImportedFileDescription);
        Result<string> full = BoundaryGuard.Run(failure, () => Path.GetFullPath(path));
        return full.TryGetValue(out string? value) ? value : null;
    }

    /// <summary>
    /// Creates the failure that describes an imported file. A file inside the solution is named by its solution-relative path
    /// with forward slashes; a file outside it gets the generic detail, because its failures would show what the disk holds.
    /// The decision is on the spelling of the path; <see cref="OnRealPlace{T}"/> corrects it for a path that a link leads out.
    /// </summary>
    /// <param name="fullPath">The full path of the imported file.</param>
    /// <param name="solutionDirectory">The folder that holds the solution.</param>
    /// <returns>The failure to pass to the file reader.</returns>
    public static BoundaryFailure FailureFor(string fullPath, string solutionDirectory)
    {
        string relative = ProjectPath.Relative(ProjectPath.From(solutionDirectory), ProjectPath.From(fullPath)).Value;
        if (IsInside(relative))
        {
            return new BoundaryFailure(
                ErrorCode.ProjectUnreadable,
                fullPath,
                ImportedFileDescription,
                FailureDisclosure.ImportedInside,
                relative);
        }

        return new BoundaryFailure(ErrorCode.ProjectUnreadable, fullPath, ImportedFileDescription, FailureDisclosure.ImportedOutside);
    }

    /// <summary>
    /// Gives a failed read of a file inside the solution the generic detail when a symbolic link on its path leads outside the
    /// solution, so that the failure does not tell the size, existence, kind or permissions of the file outside. Only a
    /// failure is checked, so a file that reads costs no extra look at the disk.
    /// </summary>
    /// <typeparam name="T">The type of the read value.</typeparam>
    /// <param name="read">The result of the read.</param>
    /// <param name="failure">The failure that the read was given, from <see cref="FailureFor"/>.</param>
    /// <param name="solutionDirectory">The folder that holds the solution.</param>
    /// <returns>The read, or the generic failure for a path that leads outside.</returns>
    public static Result<T> OnRealPlace<T>(Result<T> read, BoundaryFailure failure, string solutionDirectory)
    {
        if (read.IsSuccess
            || failure.Disclosure != FailureDisclosure.ImportedInside
            || LinkedPaths.StaysInside(failure.Path, solutionDirectory))
        {
            return read;
        }

        var outside = new BoundaryFailure(failure.Code, failure.Path, failure.Description, FailureDisclosure.ImportedOutside);
        return outside.Fail<T>(BoundaryFailure.GenericDetail);
    }

    /// <summary>
    /// Gets the full path that an Import element names, as seen from the file that holds the element.
    /// </summary>
    /// <param name="importingFile">The full path of the file that holds the Import element.</param>
    /// <param name="project">The Project attribute of the element, exactly as written.</param>
    /// <returns>The full path, or null when the path needs a property other than MSBuildThisFileDirectory, a property
    /// function, an item list or a wildcard, which this version does not decide.</returns>
    public static string? ImportedPath(string importingFile, string project)
    {
        string text = project.Replace('\\', '/');
        bool relativeToFile = text.StartsWith(ThisFileDirectory, StringComparison.OrdinalIgnoreCase);
        string rest = relativeToFile ? text[ThisFileDirectory.Length..].TrimStart('/') : text;
        if (IsUndecided(rest))
        {
            return null;
        }

        string folder = Path.GetDirectoryName(importingFile) ?? string.Empty;
        if (relativeToFile)
        {
            return FullPath(folder + "/" + rest);
        }

        string combined = ProjectPath.IsRooted(text) ? text : Path.Combine(folder, text);
        return FullPath(combined);
    }

    /// <summary>
    /// Tells whether a full path is inside the solution folder: below it as it is written, and still below it once the symbolic
    /// links on the way are followed. A link that cannot be followed counts as leaving the folder.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <param name="solutionDirectory">The folder that holds the solution.</param>
    /// <returns>True for a path that leads to a place below the solution folder.</returns>
    public static bool IsInsideSolution(string fullPath, string solutionDirectory)
    {
        return IsInside(ProjectPath.Relative(ProjectPath.From(solutionDirectory), ProjectPath.From(fullPath)).Value)
            && LinkedPaths.StaysInside(fullPath, solutionDirectory);
    }

    private static bool IsInside(string relative)
    {
        return relative.Length > 0
            && !Path.IsPathRooted(relative)
            && !string.Equals(relative, "..", StringComparison.Ordinal)
            && !relative.StartsWith("../", StringComparison.Ordinal);
    }

    private static bool IsUndecided(string text)
    {
        return text.Contains("$(", StringComparison.Ordinal)
            || text.Contains("@(", StringComparison.Ordinal)
            || text.Contains("%(", StringComparison.Ordinal)
            || text.IndexOfAny(['*', '?']) >= 0;
    }
}

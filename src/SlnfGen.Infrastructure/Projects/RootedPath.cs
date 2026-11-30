using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Recognises absolute paths written in project files and collapses their <c>..</c> segments, which
/// <see cref="ProjectPath.Combine"/> does only for relative paths.
/// </summary>
internal static class RootedPath
{
    private const char UnixSeparator = '/';
    private const char WindowsSeparator = '\\';
    private const char DriveSeparator = ':';

    /// <summary>
    /// Checks whether a path text is absolute, either rooted at a separator or starting with a drive letter.
    /// </summary>
    /// <param name="text">The path text with either separator style.</param>
    /// <returns>True when the path does not depend on the folder it is read from.</returns>
    public static bool IsRooted(string text)
    {
        bool startsWithSeparator = text.StartsWith(UnixSeparator) || text.StartsWith(WindowsSeparator);
        bool startsWithDrive = text.Length >= 2 && text[1] == DriveSeparator;
        return startsWithSeparator || startsWithDrive;
    }

    /// <summary>
    /// Normalises an absolute path text: separators are unified and <c>..</c> segments are resolved.
    /// </summary>
    /// <param name="rootedText">An absolute path text, as checked by <see cref="IsRooted"/>.</param>
    /// <returns>The normalised absolute path.</returns>
    public static ProjectPath Normalise(string rootedText)
    {
        string forwardSlashes = rootedText.Replace(WindowsSeparator, UnixSeparator);
        int rootLength = forwardSlashes.StartsWith(UnixSeparator) ? 1 : 2;
        var root = ProjectPath.From(forwardSlashes[..rootLength]);
        return root.Combine(forwardSlashes[rootLength..].TrimStart(UnixSeparator));
    }
}

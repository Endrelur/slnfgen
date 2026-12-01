using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Turns an absolute path, as a project file writes it, into a normalised project path with its <c>..</c> segments resolved.
/// </summary>
internal static class RootedPath
{
    /// <summary>
    /// Normalises an absolute path text: separators are unified and <c>..</c> segments are resolved.
    /// </summary>
    /// <param name="rootedText">An absolute path text, as checked by <see cref="ProjectPath.IsRooted"/>.</param>
    /// <returns>The normalised absolute path.</returns>
    public static ProjectPath Normalise(string rootedText)
    {
        string forwardSlashes = rootedText.Replace(PathSeparators.Backslash, PathSeparators.Forward);
        int rootLength = forwardSlashes.StartsWith(PathSeparators.Forward) ? 1 : 2;
        var root = ProjectPath.From(forwardSlashes[..rootLength]);
        return root.Combine(forwardSlashes[rootLength..].TrimStart(PathSeparators.Forward));
    }
}

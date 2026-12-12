using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Tells where a path leads once the symbolic links on the way are followed, so that a file reached through a link inside a
/// folder is judged by its real place, not by the spelling of its path.
/// </summary>
internal static class LinkedPaths
{
    // The number of links that one resolution follows, as Linux allows before it reports a loop.
    private const int MaxLinks = 40;
    private const string PathDescription = "Path";

    private static readonly char[] Separators = ['/', '\\'];

    private static readonly StringComparer Comparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    /// <summary>
    /// Tells whether a full path below a folder stays below it when every symbolic link on the way below the folder is
    /// followed. A link that cannot be followed, or a chain of more than 40 links, counts as leaving the folder.
    /// </summary>
    /// <param name="fullPath">The full path, which is below the folder as it is written.</param>
    /// <param name="folder">The folder.</param>
    /// <returns>True when the path and every link on it stay below the folder, or the real place of the folder.</returns>
    public static bool StaysInside(string fullPath, string folder)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        if (FirstLinkBelow(fullPath, root) is null)
        {
            return true;
        }

        string? real = RealPath(fullPath);
        if (real is null)
        {
            return false;
        }

        if (IsBelow(real, root))
        {
            return true;
        }

        string? realRoot = RealPath(root);
        return realRoot is not null && IsBelow(real, realRoot);
    }

    private static string? RealPath(string path)
    {
        string current = Path.GetFullPath(path);
        for (int links = 0; links <= MaxLinks; links++)
        {
            string? link = FirstLinkBelow(current, Path.GetPathRoot(current) ?? string.Empty);
            if (link is null)
            {
                return current;
            }

            string? target = FinalTarget(link);
            if (target is null)
            {
                return null;
            }

            current = Path.GetFullPath(target + current[link.Length..]);
        }

        return null;
    }

    /// <summary>
    /// Finds the first segment below a folder that is a symbolic link. A segment that does not exist ends the search, because
    /// nothing below it can be a link.
    /// </summary>
    private static string? FirstLinkBelow(string path, string root)
    {
        if (path.Length <= root.Length)
        {
            return null;
        }

        int index = root.Length;
        while (true)
        {
            int next = path.IndexOfAny(Separators, index + 1);
            string prefix = next < 0 ? path : path[..next];
            bool? link = IsLink(prefix);
            if (link != false)
            {
                return link == true ? prefix : null;
            }

            if (next < 0)
            {
                return null;
            }

            index = next;
        }
    }

    private static bool? IsLink(string path)
    {
        Result<bool> link = BoundaryGuard.Run(
            FailureOf(path),
            () => (File.GetAttributes(path) & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint);
        return link.TryGetValue(out bool value) ? value : null;
    }

    private static string? FinalTarget(string link)
    {
        Result<string> target = BoundaryGuard.Run(
            FailureOf(link),
            () => new FileInfo(link).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? string.Empty);
        return target.TryGetValue(out string? value) && value.Length > 0 ? value : null;
    }

    private static BoundaryFailure FailureOf(string path)
    {
        return new BoundaryFailure(ErrorCode.ProjectUnreadable, path, PathDescription);
    }

    private static bool IsBelow(string path, string root)
    {
        if (Comparer.Equals(path, root))
        {
            return true;
        }

        string prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return path.StartsWith(prefix, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }
}

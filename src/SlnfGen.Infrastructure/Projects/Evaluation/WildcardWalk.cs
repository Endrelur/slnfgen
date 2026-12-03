using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Walks the folders under the literal part of a wildcard pattern and keeps the files whose full path matches the pattern and
/// none of its excludes. The walk stops at the depth that the pattern can reach, unless the pattern has <c>**</c>.
/// </summary>
/// <param name="pattern">The segments of the pattern.</param>
/// <param name="excludes">The segments of each exclude pattern.</param>
/// <param name="maxMatches">The number of files above which the walk stops and the match is capped.</param>
/// <param name="maxDepth">The number of folders below the literal part that the walk enters.</param>
/// <param name="budget">The bounds on the folders that the walk visits; past one, the walk stops and adds no file.</param>
internal sealed class WildcardWalk(
    IReadOnlyList<string> pattern,
    IReadOnlyList<IReadOnlyList<string>> excludes,
    int maxMatches,
    int maxDepth,
    WalkBudget budget)
{
    private const string FolderDescription = "Folder";
    private const string UnreadableReason = "reaches a folder that cannot be read, such as a path that is too long";

    private static readonly EnumerationOptions FileOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
    };

    private static readonly EnumerationOptions DirectoryOptions = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private readonly List<string> found = [];
    private bool capped;
    private int links;
    private int visited;
    private string? stopReason;

    /// <summary>
    /// Walks the folder and returns what it matched.
    /// </summary>
    /// <param name="root">The literal part of the pattern as a folder.</param>
    /// <returns>The matches, sorted, or a capped result.</returns>
    public WildcardMatches Run(string root)
    {
        Walk(root, depth: 0);
        if (stopReason is not null)
        {
            return new WildcardMatches([], Capped: false, StopReason: stopReason);
        }

        if (capped)
        {
            return new WildcardMatches([], Capped: true);
        }

        found.Sort(StringComparer.Ordinal);
        return new WildcardMatches(found, Capped: false, Links: links);
    }

    private bool Walk(string directory, int depth)
    {
        stopReason = ReasonToStop(depth);
        if (stopReason is not null)
        {
            return false;
        }

        // A path that is too long, or a folder that went away, ends the walk: what it matched so far may be only part.
        var failure = new BoundaryFailure(ErrorCode.ProjectUnreadable, directory, FolderDescription);
        Result<bool> walked = BoundaryGuard.Run(failure, () => WalkFolder(directory, depth));
        if (walked.TryGetValue(out bool completed))
        {
            return completed;
        }

        stopReason ??= UnreadableReason;
        return false;
    }

    private string? ReasonToStop(int depth)
    {
        if (depth > budget.MaxDepth)
        {
            return budget.DepthReason;
        }

        visited++;
        if (visited > budget.MaxDirectories)
        {
            return budget.DirectoriesReason;
        }

        return budget.TryTakeFolder() ? null : budget.RunReason;
    }

    private bool WalkFolder(string directory, int depth)
    {
        // The files are enumerated with their attributes, so that a matching symbolic link is counted and not read; a link is never
        // followed, so a link loop cannot make the walk go on.
        foreach (FileInfo file in new DirectoryInfo(directory).EnumerateFiles("*", FileOptions))
        {
            string path = JoinPath(directory, file.Name);
            if (!IsMatch(path))
            {
                continue;
            }

            if (file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                links++;
                continue;
            }

            if (found.Count == maxMatches)
            {
                capped = true;
                return false;
            }

            found.Add(path);
        }

        if (depth >= maxDepth)
        {
            return true;
        }

        foreach (string subdirectory in Directory.EnumerateDirectories(directory, "*", DirectoryOptions))
        {
            if (!Walk(subdirectory, depth + 1))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsMatch(string path)
    {
        List<string> segments = GlobPattern.Split(path);
        if (!GlobPattern.Matches(pattern, segments))
        {
            return false;
        }

        foreach (IReadOnlyList<string> exclude in excludes)
        {
            if (GlobPattern.Matches(exclude, segments))
            {
                return false;
            }
        }

        return true;
    }

    private static string JoinPath(string directory, string name)
    {
        return directory.EndsWith('/') ? directory + name : directory + "/" + name;
    }
}

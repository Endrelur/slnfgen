namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Walks the folders under the literal part of a wildcard pattern and keeps the files whose full path matches the pattern and
/// none of its excludes. The walk stops at the depth that the pattern can reach, unless the pattern has <c>**</c>.
/// </summary>
/// <param name="pattern">The segments of the pattern.</param>
/// <param name="excludes">The segments of each exclude pattern.</param>
/// <param name="maxMatches">The number of files above which the walk stops and the match is capped.</param>
/// <param name="maxDepth">The number of folders below the literal part that the walk enters.</param>
internal sealed class WildcardWalk(
    IReadOnlyList<string> pattern,
    IReadOnlyList<IReadOnlyList<string>> excludes,
    int maxMatches,
    int maxDepth)
{
    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private readonly List<string> found = [];
    private bool capped;

    /// <summary>
    /// Walks the folder and returns what it matched.
    /// </summary>
    /// <param name="root">The literal part of the pattern as a folder.</param>
    /// <returns>The matches, sorted, or a capped result.</returns>
    public WildcardMatches Run(string root)
    {
        Walk(root, depth: 0);
        if (capped)
        {
            return new WildcardMatches([], Capped: true);
        }

        found.Sort(StringComparer.Ordinal);
        return new WildcardMatches(found, Capped: false);
    }

    private bool Walk(string directory, int depth)
    {
        foreach (string file in Directory.EnumerateFiles(directory, "*", Options))
        {
            string path = JoinPath(directory, Path.GetFileName(file));
            if (!IsMatch(path))
            {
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

        foreach (string subdirectory in Directory.EnumerateDirectories(directory, "*", Options))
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

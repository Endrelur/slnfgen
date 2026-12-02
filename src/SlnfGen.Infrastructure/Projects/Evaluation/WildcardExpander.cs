namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Expands one wildcard pattern against the disk. The walk starts at the literal part of the pattern, so a pattern under a
/// folder that does not exist costs nothing.
/// </summary>
/// <param name="maxMatches">The number of files above which a pattern is capped.</param>
internal sealed class WildcardExpander(int maxMatches)
{
    /// <summary>
    /// The default cap on the files one pattern may match.
    /// </summary>
    public const int DefaultMaxMatches = 50_000;

    /// <summary>
    /// Expands a pattern.
    /// </summary>
    /// <param name="fullPattern">The pattern as a full path.</param>
    /// <param name="fullExcludes">The exclude patterns as full paths.</param>
    /// <returns>The matches, sorted, or a capped result.</returns>
    public WildcardMatches Expand(string fullPattern, IReadOnlyList<string> fullExcludes)
    {
        List<string> pattern = GlobPattern.Split(fullPattern);
        int literal = LiteralSegmentCount(pattern);
        string root = RootOf(pattern, literal);
        if (!Directory.Exists(root))
        {
            return new WildcardMatches([], Capped: false);
        }

        bool anyFolders = pattern.Contains("**");
        int maxDepth = anyFolders ? int.MaxValue : pattern.Count - literal - 1;
        List<IReadOnlyList<string>> excludes = [.. fullExcludes.Select(GlobPattern.Split)];
        return new WildcardWalk(pattern, excludes, maxMatches, maxDepth).Run(root);
    }

    private static int LiteralSegmentCount(List<string> pattern)
    {
        int count = 0;
        while (count < pattern.Count && !GlobPattern.IsWildcardSegment(pattern[count]))
        {
            count++;
        }

        return count;
    }

    private static string RootOf(List<string> pattern, int literal)
    {
        // A rooted pattern starts with an empty segment, so a pattern whose only literal segment is that one is rooted at "/".
        if (literal == 1 && pattern[0].Length == 0)
        {
            return "/";
        }

        return string.Join('/', pattern.Take(literal));
    }
}

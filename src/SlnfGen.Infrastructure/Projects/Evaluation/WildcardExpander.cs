namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Expands one wildcard pattern against the disk. The walk starts at the literal part of the pattern, so a pattern under a
/// folder that does not exist costs nothing. A pattern or an exclude with more than
/// <see cref="GlobPattern.MaxWildcardSegments"/> segments from its first wildcard on is not expanded.
/// </summary>
/// <param name="maxMatches">The number of files above which a pattern is capped.</param>
internal sealed class WildcardExpander(int maxMatches)
{

    /// <summary>
    /// The default cap on the files one pattern may match.
    /// </summary>
    public const int DefaultMaxMatches = 50_000;

    /// <summary>
    /// Gets the bounds on the folders that the walks visit: the default bounds of a run unless set.
    /// </summary>
    public WalkBudget Budget { get; init; } = WalkBudget.Default();

    /// <summary>
    /// Expands a pattern.
    /// </summary>
    /// <param name="fullPattern">The pattern as a full path.</param>
    /// <param name="fullExcludes">The exclude patterns as full paths.</param>
    /// <returns>The matches, sorted, or a capped result.</returns>
    public WildcardMatches Expand(string fullPattern, IReadOnlyList<string> fullExcludes)
    {
        List<string> pattern = GlobPattern.Compile(fullPattern);
        List<IReadOnlyList<string>> excludes = [.. fullExcludes.Select(GlobPattern.Compile)];
        if (IsTooComplex(pattern) || excludes.Any(IsTooComplex))
        {
            return new WildcardMatches([], Capped: false, TooComplex: true);
        }

        int literal = LiteralSegmentCount(pattern);
        string root = RootOf(pattern, literal);
        if (!Directory.Exists(root))
        {
            return new WildcardMatches([], Capped: false);
        }

        bool anyFolders = pattern.Contains("**");
        int maxDepth = anyFolders ? int.MaxValue : pattern.Count - literal - 1;
        return new WildcardWalk(pattern, literal, excludes, maxMatches, maxDepth, Budget).Run(root);
    }

    private static bool IsTooComplex(IReadOnlyList<string> pattern)
    {
        return GlobPattern.WildcardSegmentCount(pattern) > GlobPattern.MaxWildcardSegments;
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

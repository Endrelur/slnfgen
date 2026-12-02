namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Matches MSBuild file patterns: <c>*</c> and <c>?</c> inside one name, and <c>**</c> for zero or more folders. Names are
/// compared without case, as MSBuild compares them on every platform.
/// </summary>
/// <remarks>
/// Patterns and paths are full paths split into segments. The matcher is recursive over the segments of the pattern. A pattern
/// with two or more <c>**</c> segments remembers the states that failed, so its cost is bounded by the product of the number
/// of pattern segments and path segments, whatever the number of <c>**</c> segments.
/// </remarks>
internal static class GlobPattern
{
    private const string AnyFolders = "**";

    /// <summary>
    /// Tells whether one name matches a pattern segment, with <c>*</c> and <c>?</c>, and with names compared without case.
    /// </summary>
    /// <param name="pattern">The pattern segment.</param>
    /// <param name="name">The name to test.</param>
    /// <returns>True when the name matches.</returns>
    public static bool NameMatches(string pattern, string name)
    {
        // The last star is the one that absorbs the characters a later mismatch would otherwise reject, so a single backtrack
        // point is enough for these patterns.
        int patternIndex = 0;
        int nameIndex = 0;
        int starIndex = -1;
        int starNameIndex = 0;
        while (nameIndex < name.Length)
        {
            if (patternIndex < pattern.Length && IsSingleMatch(pattern[patternIndex], name[nameIndex]))
            {
                patternIndex++;
                nameIndex++;
            }
            else if (patternIndex < pattern.Length && pattern[patternIndex] == '*')
            {
                starIndex = patternIndex;
                patternIndex++;
                starNameIndex = nameIndex;
            }
            else if (starIndex >= 0)
            {
                patternIndex = starIndex + 1;
                starNameIndex++;
                nameIndex = starNameIndex;
            }
            else
            {
                return false;
            }
        }

        while (patternIndex < pattern.Length && pattern[patternIndex] == '*')
        {
            patternIndex++;
        }

        return patternIndex == pattern.Length;
    }

    /// <summary>
    /// Tells whether a full path matches a full pattern. Both are split on forward and back slashes.
    /// </summary>
    /// <param name="pattern">The pattern, as a full path with wildcards.</param>
    /// <param name="path">The full path to test.</param>
    /// <returns>True when the path matches.</returns>
    public static bool Matches(string pattern, string path)
    {
        return Matches(Split(pattern), Split(path));
    }

    /// <summary>
    /// Tells whether the segments of a path match the segments of a pattern.
    /// </summary>
    /// <param name="pattern">The segments of the pattern, from <see cref="Split"/>.</param>
    /// <param name="path">The segments of the path, from <see cref="Split"/>.</param>
    /// <returns>True when the path matches.</returns>
    public static bool Matches(IReadOnlyList<string> pattern, IReadOnlyList<string> path)
    {
        // The table is allocated only for patterns where one <c>**</c> can take several spans, so the common pattern costs nothing.
        bool[]? failed = CountAnyFolders(pattern) >= 2 ? new bool[pattern.Count * (path.Count + 1)] : null;
        return SegmentsMatch(pattern, path, 0, 0, failed);
    }

    /// <summary>
    /// Splits a path or pattern into segments on forward and back slashes. A leading slash gives an empty first segment, so a
    /// rooted pattern matches only rooted paths.
    /// </summary>
    /// <param name="text">The path or pattern.</param>
    /// <returns>The segments, in order.</returns>
    public static List<string> Split(string text)
    {
        return [.. text.Replace('\\', '/').Split('/')];
    }

    /// <summary>
    /// Tells whether a segment holds a wildcard, which makes the segment and every later one unknown until the disk is read.
    /// </summary>
    /// <param name="segment">The segment.</param>
    /// <returns>True when it holds <c>*</c> or <c>?</c>.</returns>
    public static bool IsWildcardSegment(string segment)
    {
        return segment.IndexOfAny(['*', '?']) >= 0;
    }

    private static bool IsSingleMatch(char pattern, char name)
    {
        return pattern == '?' || (pattern != '*' && char.ToUpperInvariant(pattern) == char.ToUpperInvariant(name));
    }

    private static int CountAnyFolders(IReadOnlyList<string> pattern)
    {
        int count = 0;
        foreach (string segment in pattern)
        {
            if (string.Equals(segment, AnyFolders, StringComparison.Ordinal))
            {
                count++;
            }
        }

        return count;
    }

    private static bool SegmentsMatch(
        IReadOnlyList<string> pattern,
        IReadOnlyList<string> path,
        int patternIndex,
        int pathIndex,
        bool[]? failed)
    {
        if (patternIndex == pattern.Count)
        {
            return pathIndex == path.Count;
        }

        int state = (patternIndex * (path.Count + 1)) + pathIndex;
        if (failed is not null && failed[state])
        {
            return false;
        }

        bool matched = SegmentMatchesFrom(pattern, path, patternIndex, pathIndex, failed);
        if (!matched && failed is not null)
        {
            failed[state] = true;
        }

        return matched;
    }

    private static bool SegmentMatchesFrom(
        IReadOnlyList<string> pattern,
        IReadOnlyList<string> path,
        int patternIndex,
        int pathIndex,
        bool[]? failed)
    {
        if (string.Equals(pattern[patternIndex], AnyFolders, StringComparison.Ordinal))
        {
            for (int skip = pathIndex; skip <= path.Count; skip++)
            {
                if (SegmentsMatch(pattern, path, patternIndex + 1, skip, failed))
                {
                    return true;
                }
            }

            return false;
        }

        return pathIndex < path.Count
            && NameMatches(pattern[patternIndex], path[pathIndex])
            && SegmentsMatch(pattern, path, patternIndex + 1, pathIndex + 1, failed);
    }
}

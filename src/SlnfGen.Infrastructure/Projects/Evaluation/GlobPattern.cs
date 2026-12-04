namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Matches MSBuild file patterns: <c>*</c> and <c>?</c> inside one name, and <c>**</c> for zero or more folders. Names are
/// compared without case, as MSBuild compares them on every platform.
/// </summary>
/// <remarks>
/// Patterns and paths are full paths split into segments. Consecutive <c>**</c> segments mean the same as one, so they are
/// merged first. The matcher fills one row of states per pattern segment, without recursion, so its cost is the product of the
/// number of pattern segments and path segments, and its stack use does not depend on the pattern.
/// </remarks>
internal static class GlobPattern
{
    /// <summary>
    /// The number of segments, from the first wildcard on, above which a pattern is too complex to expand.
    /// </summary>
    public const int MaxWildcardSegments = 64;

    private const string AnyFolders = "**";

    // Path segments are few, so the two rows of states fit on the stack; a path of more segments gets them on the heap.
    private const int MaxStackStates = 256;

    /// <summary>
    /// Tells whether one name matches a pattern segment, with <c>*</c> and <c>?</c>, and with names compared without case.
    /// </summary>
    /// <param name="pattern">The pattern segment.</param>
    /// <param name="name">The name to test.</param>
    /// <returns>True when the name matches.</returns>
    public static bool NameMatches(string pattern, ReadOnlySpan<char> name)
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
        return Matches(Compile(pattern), Split(path));
    }

    /// <summary>
    /// Tells whether the segments of a path match the segments of a pattern.
    /// </summary>
    /// <param name="pattern">The segments of the pattern, from <see cref="Split"/> or <see cref="Compile"/>.</param>
    /// <param name="path">The segments of the path, from <see cref="Split"/>.</param>
    /// <returns>True when the path matches.</returns>
    public static bool Matches(IReadOnlyList<string> pattern, IReadOnlyList<string> path)
    {
        int first = IndexOfAnyFolders(pattern);
        if (first < 0)
        {
            return MatchesOneToOne(pattern, path);
        }

        // The segments before the first ** and after the last ** match one path segment each, at a fixed place, so they are
        // checked directly (the file name first, as it rejects most paths); only the part between runs on the states.
        int last = LastIndexOfAnyFolders(pattern);
        int tail = pattern.Count - last - 1;
        if (path.Count < first + tail)
        {
            return false;
        }

        for (int index = 0; index < tail; index++)
        {
            if (!NameMatches(pattern[last + 1 + index], path[path.Count - tail + index]))
            {
                return false;
            }
        }

        for (int index = 0; index < first; index++)
        {
            if (!NameMatches(pattern[index], path[index]))
            {
                return false;
            }
        }

        return first == last || MiddleMatches(pattern, first, last, path, first, path.Count - tail);
    }

    private static bool MiddleMatches(IReadOnlyList<string> pattern, int first, int last, IReadOnlyList<string> path, int start, int end)
    {
        // Row j of the states tells whether the pattern segments so far match the first j path segments of the part. Two rows
        // are enough.
        int width = end - start + 1;
        Span<bool> rows = width <= MaxStackStates ? stackalloc bool[2 * width] : new bool[2 * width];
        Span<bool> current = rows[..width];
        Span<bool> next = rows[width..];
        current.Clear();
        current[0] = true;
        for (int segment = first; segment <= last; segment++)
        {
            if (!Advance(pattern[segment], path, start, current, next))
            {
                return false;
            }

            Span<bool> swap = current;
            current = next;
            next = swap;
        }

        return current[width - 1];
    }

    private static int IndexOfAnyFolders(IReadOnlyList<string> pattern)
    {
        for (int index = 0; index < pattern.Count; index++)
        {
            if (IsAnyFolders(pattern[index]))
            {
                return index;
            }
        }

        return -1;
    }

    private static int LastIndexOfAnyFolders(IReadOnlyList<string> pattern)
    {
        for (int index = pattern.Count - 1; index >= 0; index--)
        {
            if (IsAnyFolders(pattern[index]))
            {
                return index;
            }
        }

        return -1;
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
    /// Splits a pattern into segments as <see cref="Split"/> does, and merges each run of consecutive <c>**</c> segments into
    /// one, which matches the same paths.
    /// </summary>
    /// <param name="text">The pattern.</param>
    /// <returns>The segments, in order, with no two <c>**</c> segments next to each other.</returns>
    public static List<string> Compile(string text)
    {
        List<string> segments = Split(text);
        List<string> merged = new(segments.Count);
        foreach (string segment in segments)
        {
            bool repeat = merged.Count > 0 && IsAnyFolders(segment) && IsAnyFolders(merged[^1]);
            if (!repeat)
            {
                merged.Add(segment);
            }
        }

        return merged;
    }

    /// <summary>
    /// Counts the segments of a compiled pattern from its first wildcard segment on, which is the part that the walk of the
    /// disk and the matcher interpret.
    /// </summary>
    /// <param name="pattern">The segments of the pattern, from <see cref="Compile"/>.</param>
    /// <returns>The number of segments from the first wildcard segment to the end, or 0 when there is none.</returns>
    public static int WildcardSegmentCount(IReadOnlyList<string> pattern)
    {
        for (int index = 0; index < pattern.Count; index++)
        {
            if (IsWildcardSegment(pattern[index]))
            {
                return pattern.Count - index;
            }
        }

        return 0;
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

    /// <summary>
    /// Tells whether a segment is <c>**</c>, which takes zero or more folders.
    /// </summary>
    /// <param name="segment">The segment.</param>
    /// <returns>True for <c>**</c>.</returns>
    public static bool IsAnyFolders(string segment)
    {
        return string.Equals(segment, AnyFolders, StringComparison.Ordinal);
    }

    private static bool MatchesOneToOne(IReadOnlyList<string> pattern, IReadOnlyList<string> path)
    {
        if (pattern.Count != path.Count)
        {
            return false;
        }

        for (int index = 0; index < pattern.Count; index++)
        {
            if (!NameMatches(pattern[index], path[index]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Fills the next row of states from the current one for one pattern segment, and tells whether any state is still alive.
    /// </summary>
    private static bool Advance(string segment, IReadOnlyList<string> path, int start, ReadOnlySpan<bool> current, Span<bool> next)
    {
        bool alive = false;
        if (IsAnyFolders(segment))
        {
            // ** takes zero or more names, so a state reached at j is also reached at every later j.
            bool reached = false;
            for (int index = 0; index < current.Length; index++)
            {
                reached |= current[index];
                next[index] = reached;
            }

            return reached;
        }

        next[0] = false;
        for (int index = 1; index < current.Length; index++)
        {
            next[index] = current[index - 1] && NameMatches(segment, path[start + index - 1]);
            alive |= next[index];
        }

        return alive;
    }
}

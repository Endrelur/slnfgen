using System.Text;

namespace SlnfGen.Domain.Projects;

/// <summary>
/// Identifies a project or folder by one normalised path, so that the same project always compares equal regardless
/// of how a file spelled it.
/// </summary>
/// <remarks>
/// Create instances with <see cref="From"/>. Equality and hashing ignore case, because Windows and macOS file systems
/// do. A path keeps its <c>..</c> segments until <see cref="Combine"/> resolves them against a directory.
/// </remarks>
public readonly record struct ProjectPath
{
    private const char Separator = PathSeparators.Forward;
    private const char WindowsSeparator = PathSeparators.Backslash;
    private const char DriveSeparator = PathSeparators.Drive;
    private const string ParentSegment = "..";

    private readonly string? value;

    private ProjectPath(string value)
    {
        this.value = value;
    }

    /// <summary>
    /// Gets the normalised path with forward slashes and no trailing separator.
    /// </summary>
    public string Value => Text;

    private string Text => value ?? string.Empty;

    /// <summary>
    /// Gets the last segment of the path, including its extension.
    /// </summary>
    public string FileName
    {
        get
        {
            int lastSeparatorIndex = Text.LastIndexOf(Separator);
            return Text[(lastSeparatorIndex + 1)..];
        }
    }

    /// <summary>
    /// Gets the last segment of the path without its last extension.
    /// </summary>
    public string NameWithoutExtension => Path.GetFileNameWithoutExtension(FileName);

    /// <summary>
    /// Gets the path of the folder that contains this path. A file directly at the root has an empty directory.
    /// </summary>
    public ProjectPath Directory
    {
        get
        {
            int lastSeparatorIndex = Text.LastIndexOf(Separator);
            if (lastSeparatorIndex < 0)
            {
                return new ProjectPath(string.Empty);
            }

            if (lastSeparatorIndex == 0)
            {
                return new ProjectPath(Separator.ToString());
            }

            return new ProjectPath(Text[..lastSeparatorIndex]);
        }
    }

    /// <summary>
    /// Creates a normalised path from text written with either separator style.
    /// </summary>
    /// <param name="path">The path as written in a file or on the command line.</param>
    /// <returns>The normalised path.</returns>
    public static ProjectPath From(string path)
    {
        if (IsNormalised(path))
        {
            return new ProjectPath(path);
        }

        string forwardSlashes = path.Replace(WindowsSeparator, Separator);
        bool isRooted = forwardSlashes.StartsWith(Separator);
        var resolved = new ResolvedSegments(capacity: forwardSlashes.Length);
        resolved.AppendResolvingParents(new SegmentCursor(forwardSlashes), isRooted);

        return new ProjectPath(resolved.ToText(isRooted));
    }

    /// <summary>
    /// Tells whether a path text is rooted: it starts with a separator, or with an ASCII drive letter and a colon. A rooted
    /// path does not depend on the folder it is read from, so it is never resolved against one.
    /// </summary>
    /// <param name="text">The path text with either separator style.</param>
    /// <returns>True when the path text is rooted.</returns>
    public static bool IsRooted(string text)
    {
        bool startsWithSeparator = text.Length > 0 && PathSeparators.IsSeparator(text[0]);
        bool startsWithDrive = text.Length >= 2 && char.IsAsciiLetter(text[0]) && text[1] == DriveSeparator;
        return startsWithSeparator || startsWithDrive;
    }

    /// <summary>
    /// Resolves a path relative to this directory, applying <c>..</c> segments.
    /// </summary>
    /// <remarks>
    /// This is called once per project reference, so it works on spans and builds the result in one buffer. The list
    /// version allocated about 1.3 KB and took 0.6 us per call; this one allocates about 0.7 KB and takes 0.3 us
    /// (BenchmarkDotNet, docs/performance.md).
    /// </remarks>
    /// <param name="relative">A relative path, or an absolute path that replaces this directory.</param>
    /// <returns>The resolved path.</returns>
    public ProjectPath Combine(string relative)
    {
        string forwardSlashes = relative.Replace(WindowsSeparator, Separator);
        if (IsRooted(forwardSlashes))
        {
            return From(forwardSlashes);
        }

        if (IsNormalised(Text) && IsNormalised(forwardSlashes))
        {
            // Neither part has a segment to resolve, so joining them gives the same text as resolving would.
            return new ProjectPath($"{Text}{Separator}{forwardSlashes}");
        }

        bool isRooted = Text.StartsWith(Separator);
        var resolved = new ResolvedSegments(capacity: Text.Length + forwardSlashes.Length);
        resolved.AppendResolvingParents(new SegmentCursor(Text), isRooted);
        resolved.AppendResolvingParents(new SegmentCursor(forwardSlashes), isRooted);

        return new ProjectPath(resolved.ToText(isRooted));
    }

    /// <summary>
    /// Expresses a path as relative to a directory, so the result can be written into a file that lives there.
    /// </summary>
    /// <remarks>
    /// Called once per project reference and once per filter entry, so it avoids the per-segment strings. The list version
    /// allocated about 2.3 KB and took 1.1 us per call; this one allocates about 1 KB and takes 0.5 us (docs/performance.md).
    /// </remarks>
    /// <param name="fromDirectory">The directory the result is relative to.</param>
    /// <param name="toPath">The path to express.</param>
    /// <returns>The relative path, using <c>..</c> to climb out of the directory.</returns>
    public static ProjectPath Relative(ProjectPath fromDirectory, ProjectPath toPath)
    {
        int commonCount = CountCommonLeadingSegments(fromDirectory.Text, toPath.Text);
        int fromCount = new SegmentCursor(fromDirectory.Text).CountRemaining();
        var remainingTo = new SegmentCursor(toPath.Text);
        remainingTo.SkipSegments(commonCount);

        var relative = new StringBuilder();
        for (int climb = commonCount; climb < fromCount; climb++)
        {
            AppendSegment(relative, "..");
        }

        while (remainingTo.TryNext(out ReadOnlySpan<char> segment))
        {
            AppendSegment(relative, segment);
        }

        return new ProjectPath(relative.ToString());
    }

    /// <summary>
    /// Compares this path with another, ignoring case.
    /// </summary>
    /// <param name="other">The path to compare with.</param>
    /// <returns>True when both paths name the same location.</returns>
    public bool Equals(ProjectPath other)
    {
        return string.Equals(Text, other.Text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Gets a hash code that is equal for paths that differ only by case.
    /// </summary>
    /// <returns>The hash code.</returns>
    public override int GetHashCode()
    {
        return StringComparer.OrdinalIgnoreCase.GetHashCode(Text);
    }

    /// <summary>
    /// Gets the normalised path text.
    /// </summary>
    /// <returns>The normalised path.</returns>
    public override string ToString()
    {
        return Text;
    }

    private static int CountCommonLeadingSegments(string first, string second)
    {
        var firstSegments = new SegmentCursor(first);
        var secondSegments = new SegmentCursor(second);
        int commonCount = 0;
        while (firstSegments.TryNext(out ReadOnlySpan<char> firstSegment)
            && secondSegments.TryNext(out ReadOnlySpan<char> secondSegment)
            && firstSegment.Equals(secondSegment, StringComparison.OrdinalIgnoreCase))
        {
            commonCount++;
        }

        return commonCount;
    }

    private static bool IsNormalised(string path)
    {
        // Normalised text has forward slashes only, an optional leading separator, and segments that are neither empty,
        // nor . nor .., so resolving it would give the same text.
        if (path.Length == 0 || path.Contains(WindowsSeparator, StringComparison.Ordinal))
        {
            return false;
        }

        int start = path[0] == Separator ? 1 : 0;
        if (start == path.Length)
        {
            return false;
        }

        while (start <= path.Length)
        {
            int end = path.IndexOf(Separator, start);
            if (end < 0)
            {
                end = path.Length;
            }

            ReadOnlySpan<char> segment = path.AsSpan(start, end - start);
            if (segment.Length == 0 || segment.Equals(".", StringComparison.Ordinal) || segment.Equals(ParentSegment, StringComparison.Ordinal))
            {
                return false;
            }

            start = end + 1;
        }

        return true;
    }

    private static void AppendSegment(StringBuilder text, ReadOnlySpan<char> segment)
    {
        if (text.Length > 0)
        {
            text.Append(Separator);
        }

        text.Append(segment);
    }

    /// <summary>
    /// Walks the segments of a path text as spans, skipping empty segments and <c>.</c>, without allocating for each segment.
    /// </summary>
    private struct SegmentCursor(string text)
    {
        private int position;

        /// <summary>
        /// Moves to the next segment that a path keeps.
        /// </summary>
        /// <param name="segment">The segment text, valid while the source text lives.</param>
        /// <returns>False when no segment is left.</returns>
        public bool TryNext(out ReadOnlySpan<char> segment)
        {
            while (position < text.Length)
            {
                int end = text.IndexOf(Separator, position);
                if (end < 0)
                {
                    end = text.Length;
                }

                ReadOnlySpan<char> candidate = text.AsSpan(position, end - position);
                position = end + 1;
                if (candidate.Length > 0 && !candidate.Equals(".", StringComparison.Ordinal))
                {
                    segment = candidate;
                    return true;
                }
            }

            segment = default;
            return false;
        }

        /// <summary>
        /// Moves past a number of segments.
        /// </summary>
        /// <param name="count">The number of segments to skip.</param>
        public void SkipSegments(int count)
        {
            for (int skipped = 0; skipped < count && TryNext(out _); skipped++)
            {
            }
        }

        /// <summary>
        /// Counts the segments that remain from the current position, on a copy so that this cursor does not move.
        /// </summary>
        /// <returns>The number of remaining segments.</returns>
        public readonly int CountRemaining()
        {
            SegmentCursor counting = this;
            int count = 0;
            while (counting.TryNext(out _))
            {
                count++;
            }

            return count;
        }
    }

    /// <summary>
    /// Collects the segments of a combined path while <c>..</c> segments remove the segment before them, so that a
    /// combined path is built in one text buffer.
    /// </summary>
    private sealed class ResolvedSegments(int capacity)
    {
        private readonly StringBuilder text = new(capacity);
        private readonly List<ResolvedSegment> segments = [];

        /// <summary>
        /// Adds the segments of one path text, applying each <c>..</c> to the segment before it.
        /// </summary>
        /// <param name="source">The segments to add, in order.</param>
        /// <param name="isRooted">True when the combined path starts at a separator, so <c>..</c> cannot climb past the root.</param>
        public void AppendResolvingParents(SegmentCursor source, bool isRooted)
        {
            while (source.TryNext(out ReadOnlySpan<char> segment))
            {
                if (!segment.Equals(ParentSegment, StringComparison.Ordinal))
                {
                    Push(segment, isParent: false);
                    continue;
                }

                bool canRemoveSegment = segments.Count > 0 && !segments[^1].IsParent;
                if (canRemoveSegment)
                {
                    RemoveLast();
                }
                else if (!isRooted)
                {
                    Push(segment, isParent: true);
                }
            }
        }

        /// <summary>
        /// Produces the combined text, with a leading separator when the path is rooted.
        /// </summary>
        /// <param name="isRooted">True when the path starts at a separator.</param>
        /// <returns>The text of the combined path.</returns>
        public string ToText(bool isRooted)
        {
            return isRooted ? Separator + text.ToString() : text.ToString();
        }

        private void Push(ReadOnlySpan<char> segment, bool isParent)
        {
            int start = text.Length;
            AppendSegment(text, segment);
            segments.Add(new ResolvedSegment(Start: segments.Count > 0 ? start + 1 : start, IsParent: isParent));
        }

        private void RemoveLast()
        {
            ResolvedSegment last = segments[^1];
            segments.RemoveAt(segments.Count - 1);
            text.Length = segments.Count > 0 ? last.Start - 1 : 0;
        }
    }

    /// <summary>
    /// Records where one segment starts in the combined text, and whether it is a <c>..</c> step that a later segment may remove.
    /// </summary>
    /// <param name="Start">The index of the segment's first character in the combined text.</param>
    /// <param name="IsParent">True when the segment is <c>..</c>.</param>
    private readonly record struct ResolvedSegment(int Start, bool IsParent);
}

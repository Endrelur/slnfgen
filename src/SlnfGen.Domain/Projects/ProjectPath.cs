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
    private const char Separator = '/';
    private const char WindowsSeparator = '\\';
    private const char DriveSeparator = ':';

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
        string forwardSlashes = path.Replace(WindowsSeparator, Separator);
        bool isRooted = forwardSlashes.StartsWith(Separator);
        List<string> segments = SplitSegments(forwardSlashes);

        return new ProjectPath(Join(isRooted, segments));
    }

    /// <summary>
    /// Resolves a path relative to this directory, applying <c>..</c> segments.
    /// </summary>
    /// <param name="relative">A relative path, or an absolute path that replaces this directory.</param>
    /// <returns>The resolved path.</returns>
    public ProjectPath Combine(string relative)
    {
        string forwardSlashes = relative.Replace(WindowsSeparator, Separator);
        if (IsAbsolute(forwardSlashes))
        {
            return From(forwardSlashes);
        }

        bool isRooted = Text.StartsWith(Separator);
        List<string> resolved = [];
        AppendResolvingParents(resolved, isRooted, SplitSegments(Text));
        AppendResolvingParents(resolved, isRooted, SplitSegments(forwardSlashes));

        return new ProjectPath(Join(isRooted, resolved));
    }

    /// <summary>
    /// Expresses a path as relative to a directory, so the result can be written into a file that lives there.
    /// </summary>
    /// <param name="fromDirectory">The directory the result is relative to.</param>
    /// <param name="toPath">The path to express.</param>
    /// <returns>The relative path, using <c>..</c> to climb out of the directory.</returns>
    public static ProjectPath Relative(ProjectPath fromDirectory, ProjectPath toPath)
    {
        List<string> fromSegments = SplitSegments(fromDirectory.Text);
        List<string> toSegments = SplitSegments(toPath.Text);

        int commonCount = CountCommonLeadingSegments(fromSegments, toSegments);
        List<string> relativeSegments = [];
        for (int climb = commonCount; climb < fromSegments.Count; climb++)
        {
            relativeSegments.Add("..");
        }

        relativeSegments.AddRange(toSegments.Skip(commonCount));
        return new ProjectPath(Join(isRooted: false, relativeSegments));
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

    private static bool IsAbsolute(string forwardSlashes)
    {
        bool hasDrive = forwardSlashes.Length >= 2 && forwardSlashes[1] == DriveSeparator;
        return forwardSlashes.StartsWith(Separator) || hasDrive;
    }

    private static List<string> SplitSegments(string forwardSlashes)
    {
        List<string> segments = [];
        foreach (string segment in forwardSlashes.Split(Separator))
        {
            if (segment.Length == 0 || string.Equals(segment, ".", StringComparison.Ordinal))
            {
                continue;
            }

            segments.Add(segment);
        }

        return segments;
    }

    private static void AppendResolvingParents(List<string> resolved, bool isRooted, List<string> segments)
    {
        foreach (string segment in segments)
        {
            if (!string.Equals(segment, "..", StringComparison.Ordinal))
            {
                resolved.Add(segment);
                continue;
            }

            bool canRemoveSegment = resolved.Count > 0 && !string.Equals(resolved[^1], "..", StringComparison.Ordinal);
            if (canRemoveSegment)
            {
                resolved.RemoveAt(resolved.Count - 1);
            }
            else if (!isRooted)
            {
                resolved.Add(segment);
            }
        }
    }

    private static int CountCommonLeadingSegments(List<string> first, List<string> second)
    {
        int commonCount = 0;
        while (commonCount < first.Count
            && commonCount < second.Count
            && string.Equals(first[commonCount], second[commonCount], StringComparison.OrdinalIgnoreCase))
        {
            commonCount++;
        }

        return commonCount;
    }

    private static string Join(bool isRooted, List<string> segments)
    {
        string joined = string.Join(Separator, segments);
        return isRooted ? Separator + joined : joined;
    }
}

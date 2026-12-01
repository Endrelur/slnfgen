namespace SlnfGen.Domain.Projects;

/// <summary>
/// Names the characters that separate the segments of a path text and the colon that follows a drive letter. Every reader
/// of path text uses these, so that the separators are the same wherever a path is read.
/// </summary>
public static class PathSeparators
{
    /// <summary>
    /// The forward slash, which a normalised path uses.
    /// </summary>
    public const char Forward = '/';

    /// <summary>
    /// The backslash, which Windows paths use. Every reader accepts it as a separator.
    /// </summary>
    public const char Backslash = '\\';

    /// <summary>
    /// The colon that follows a drive letter, as in <c>C:</c>.
    /// </summary>
    public const char Drive = ':';

    /// <summary>
    /// Both separators, for searches over a path text.
    /// </summary>
    public static readonly char[] Both = [Forward, Backslash];

    /// <summary>
    /// Tells whether a character is one of the two separators.
    /// </summary>
    /// <param name="value">The character to check.</param>
    /// <returns>True for a forward slash or a backslash.</returns>
    public static bool IsSeparator(char value)
    {
        return value is Forward or Backslash;
    }
}

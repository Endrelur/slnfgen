namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The path functions of the expander, with the results that System.IO.Path gives for the separators of MSBuild's host.
/// </summary>
internal static class PathFunctions
{
    private const char Slash = '/';
    private const char Backslash = '\\';

    /// <summary>
    /// Gives the directory part of a path, as System.IO.Path.GetDirectoryName does: the text before the last separator, without the
    /// separators that end it; a root gives the root, and a path without a directory gives the empty text.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The directory, or the empty text.</returns>
    public static string DirectoryNameOf(string path)
    {
        int last = path.LastIndexOfAny([Slash, Backslash]);
        if (last < 0 || path.AsSpan().IndexOfAnyExcept([Slash, Backslash]) < 0)
        {
            return string.Empty;
        }

        if (last == 0)
        {
            return path[..1];
        }

        int end = last;
        while (end > 0 && path[end - 1] is Slash or Backslash)
        {
            end--;
        }

        return path[..end];
    }
}

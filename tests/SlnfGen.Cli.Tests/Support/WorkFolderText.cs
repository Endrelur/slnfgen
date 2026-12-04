namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Replaces the working folder in the output of a run with a placeholder. The output spells the folder in three ways, and a
/// test must find each of them: with the platform separators, with forward slashes (the tool writes the paths of messages with
/// forward slashes, also on Windows), and inside a JSON string, where every backslash is escaped.
/// </summary>
internal static class WorkFolderText
{
    /// <summary>
    /// The text that stands for the working folder in the expected output.
    /// </summary>
    public const string Placeholder = "{WORKDIR}";

    /// <summary>
    /// Replaces each spelling of the folder with the placeholder. The escaped spelling is the longest and is replaced first.
    /// </summary>
    /// <param name="output">The output of a run.</param>
    /// <param name="folder">The working folder, with the platform separators.</param>
    /// <returns>The output with the folder replaced.</returns>
    public static string Replace(string output, string folder)
    {
        string escaped = folder.Replace("\\", "\\\\", StringComparison.Ordinal);
        string forward = folder.Replace('\\', '/');
        string text = output.Replace(escaped, Placeholder, StringComparison.Ordinal);
        text = text.Replace(folder, Placeholder, StringComparison.Ordinal);
        return text.Replace(forward, Placeholder, StringComparison.Ordinal);
    }
}

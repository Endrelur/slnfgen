namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// The normalisation of the output of a run before it is compared with a golden: the working folder is replaced with its
/// placeholder, and the operating system's wording for an unreadable file is replaced with its placeholder. The actual output
/// and the golden are both normalised with these, so the comparison is exact everywhere else.
/// </summary>
internal static class GoldenOutput
{
    /// <summary>
    /// Replaces the working folder, in every spelling, and the operating system's wording in the output of a run.
    /// </summary>
    /// <param name="output">The output of a run.</param>
    /// <param name="folder">The working folder, with the platform separators.</param>
    /// <returns>The normalised output.</returns>
    public static string WithFolder(string output, string folder)
    {
        return OsErrorText.Normalise(WorkFolderText.Replace(output, folder));
    }

    /// <summary>
    /// Replaces the operating system's wording in a message, a line of text or a JSON string, from the actual output or from a golden.
    /// </summary>
    /// <param name="text">The text to normalise.</param>
    /// <returns>The normalised text.</returns>
    public static string Normalise(string text)
    {
        return OsErrorText.Normalise(text);
    }
}

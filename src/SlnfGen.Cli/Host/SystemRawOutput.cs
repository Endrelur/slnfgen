namespace SlnfGen.Cli.Host;

/// <summary>
/// Writes raw text to the standard output stream of the process.
/// </summary>
internal sealed class SystemRawOutput : IRawOutput
{
    /// <summary>
    /// Writes text without a line break to standard output.
    /// </summary>
    /// <param name="text">The text to write.</param>
    public void Write(string text)
    {
        Console.Out.Write(text);
    }

    /// <summary>
    /// Writes text followed by a line break to standard output.
    /// </summary>
    /// <param name="text">The text to write.</param>
    public void WriteLine(string text)
    {
        Console.Out.WriteLine(text);
    }
}

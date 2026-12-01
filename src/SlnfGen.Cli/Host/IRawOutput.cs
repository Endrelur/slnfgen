namespace SlnfGen.Cli.Host;

/// <summary>
/// Writes text to standard output without the console's markup, wrapping or colour, so that JSON and schema output stay
/// exactly as they are written.
/// </summary>
internal interface IRawOutput
{
    /// <summary>
    /// Writes text without a line break.
    /// </summary>
    /// <param name="text">The text to write.</param>
    void Write(string text);

    /// <summary>
    /// Writes text followed by a line break.
    /// </summary>
    /// <param name="text">The text to write.</param>
    void WriteLine(string text);
}

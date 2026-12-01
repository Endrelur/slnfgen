namespace SlnfGen.Cli.Rendering;

/// <summary>
/// The format of what a command prints: human-readable text or one JSON document.
/// </summary>
internal enum OutputFormat
{
    /// <summary>
    /// Lines and tables for a person at a terminal.
    /// </summary>
    Text,

    /// <summary>
    /// One JSON document on standard output, for scripts.
    /// </summary>
    Json,
}

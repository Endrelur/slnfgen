namespace SlnfGen.Cli.Rendering;

/// <summary>
/// A renderer that writes its report in one output format. Each report has one renderer per format, and the command picks
/// the one whose format the user asked for.
/// </summary>
internal interface IFormatRenderer
{
    /// <summary>
    /// Gets the format that this renderer writes.
    /// </summary>
    OutputFormat Format
    {
        get;
    }
}

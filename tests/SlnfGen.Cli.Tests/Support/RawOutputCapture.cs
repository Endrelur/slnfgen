using SlnfGen.Cli.Host;
using System.Text;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Records what a command wrote to the raw output, so that tests can check JSON and schema output without the console.
/// </summary>
internal sealed class RawOutputCapture : IRawOutput
{
    private readonly StringBuilder text = new();

    /// <summary>
    /// Gets everything written so far.
    /// </summary>
    public string Text => text.ToString();

    /// <summary>
    /// Records text without a line break.
    /// </summary>
    /// <param name="value">The text to record.</param>
    public void Write(string value)
    {
        text.Append(value);
    }

    /// <summary>
    /// Records text followed by a line break.
    /// </summary>
    /// <param name="value">The text to record.</param>
    public void WriteLine(string value)
    {
        text.Append(value).Append(Environment.NewLine);
    }
}

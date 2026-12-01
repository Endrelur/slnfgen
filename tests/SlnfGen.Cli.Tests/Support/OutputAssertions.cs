using Shouldly;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Asserts on the lines of console output, so that a test can tell whether a text stayed on one line.
/// </summary>
internal static class OutputAssertions
{
    /// <summary>
    /// Asserts that one line of the output contains the text in full.
    /// </summary>
    /// <param name="output">The console output.</param>
    /// <param name="text">The text that must appear on a single line.</param>
    public static void ShouldHaveLineContaining(string output, string text)
    {
        output.Split('\n').ShouldContain(line => line.Contains(text, StringComparison.Ordinal));
    }
}

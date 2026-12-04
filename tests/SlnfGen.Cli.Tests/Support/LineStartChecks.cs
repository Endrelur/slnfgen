using Shouldly;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Checks the lines of printed text: a value from the user must never start a line of its own in the output.
/// </summary>
internal static class LineStartChecks
{
    /// <summary>
    /// Asserts that no line of the output starts with the text, after the spaces and table borders in front of it.
    /// </summary>
    /// <param name="output">The printed output.</param>
    /// <param name="text">The text that must not start a line.</param>
    public static void ShouldNotStartALine(this string output, string text)
    {
        output.Split('\n')
            .Select(line => line.TrimStart(' ', '\t', '|', '│', '┃', '║'))
            .Where(line => line.StartsWith(text, StringComparison.Ordinal))
            .ShouldBeEmpty();
    }
}

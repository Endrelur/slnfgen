namespace SlnfGen.Cli.Rendering.Text;

/// <summary>
/// Formats values that several text reports show the same way, so that the wording and number format are defined once.
/// </summary>
internal static class TextFormatting
{
    /// <summary>
    /// Formats a duration in seconds with two decimal places, with the invariant culture so that output does not change
    /// with the machine's locale.
    /// </summary>
    /// <param name="elapsed">The duration to format.</param>
    /// <returns>The duration, such as <c>1.42 s</c>.</returns>
    public static string Elapsed(TimeSpan elapsed)
    {
        return FormattableString.Invariant($"{elapsed.TotalSeconds:0.00} s");
    }
}

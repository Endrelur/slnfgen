namespace SlnfGen.Cli.Host;

/// <summary>
/// Decides whether the console can show live animations, so that commands fall back to plain lines whenever it cannot.
/// </summary>
internal interface IConsoleCapabilities
{
    /// <summary>
    /// Decides whether spinners and progress bars may be drawn.
    /// </summary>
    /// <param name="noAnimationFlag">True when the user passed --no-animation.</param>
    /// <param name="jsonOutput">True when the output format is JSON.</param>
    /// <param name="quiet">True when the user passed --quiet.</param>
    /// <returns>True only for an interactive, ANSI-capable console without CI or NO_COLOR set.</returns>
    bool AllowsAnimation(bool noAnimationFlag, bool jsonOutput, bool quiet);
}

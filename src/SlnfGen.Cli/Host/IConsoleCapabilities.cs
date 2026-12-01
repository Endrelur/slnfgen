using SlnfGen.Cli.Progress;

namespace SlnfGen.Cli.Host;

/// <summary>
/// Decides whether the console can show live animations, so that commands fall back to plain lines whenever it cannot.
/// </summary>
internal interface IConsoleCapabilities
{
    /// <summary>
    /// Decides whether spinners and progress bars may be drawn.
    /// </summary>
    /// <param name="options">The options of the run, whose flags decide the answer.</param>
    /// <returns>True only for an interactive, ANSI-capable console without CI or NO_COLOR set.</returns>
    bool AllowsAnimation(ProgressOptions options);
}

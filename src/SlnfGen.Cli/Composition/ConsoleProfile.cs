using Spectre.Console;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Decides how wide the text console wraps. Output that is not an interactive ANSI terminal, such as redirected, piped or CI
/// output, is widened so that no message or path breaks across lines. An interactive terminal keeps the width it reports.
/// </summary>
internal static class ConsoleProfile
{
    /// <summary>
    /// The width of output that is not an interactive terminal: wide enough for any path a message prints.
    /// </summary>
    public const int UnwrappedWidth = 32767;

    /// <summary>
    /// Widens the console when it is not an interactive ANSI terminal, then returns it.
    /// </summary>
    /// <param name="console">The console the text output is written to.</param>
    /// <returns>The same console.</returns>
    public static IAnsiConsole Prepare(IAnsiConsole console)
    {
        if (!IsInteractiveAnsiTerminal(console))
        {
            console.Profile.Width = UnwrappedWidth;
        }

        return console;
    }

    private static bool IsInteractiveAnsiTerminal(IAnsiConsole console)
    {
        return console.Profile.Capabilities.Interactive && console.Profile.Capabilities.Ansi;
    }
}

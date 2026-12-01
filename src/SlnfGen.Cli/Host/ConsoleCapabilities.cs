using SlnfGen.Cli.Progress;
using Spectre.Console;

namespace SlnfGen.Cli.Host;

/// <summary>
/// Decides whether animation may be drawn in this run.
/// </summary>
internal sealed class ConsoleCapabilities(IAnsiConsole console, ICliEnvironment environment) : IConsoleCapabilities
{
    private const string ContinuousIntegrationVariable = "CI";
    private const string NoColorVariable = "NO_COLOR";

    /// <summary>
    /// Decides whether spinners and progress bars may be drawn.
    /// </summary>
    /// <param name="options">The options of the run, whose flags decide the answer.</param>
    /// <returns>True only for an interactive, ANSI-capable console without CI or NO_COLOR set.</returns>
    public bool AllowsAnimation(ProgressOptions options)
    {
        if (options.NoAnimationFlag || options.JsonOutput || options.Quiet)
        {
            return false;
        }

        if (!IsInteractiveAnsiConsole())
        {
            return false;
        }

        return !IsVariableSet(ContinuousIntegrationVariable) && !IsVariableSet(NoColorVariable);
    }

    private bool IsInteractiveAnsiConsole()
    {
        Capabilities capabilities = console.Profile.Capabilities;
        return capabilities.Interactive && capabilities.Ansi;
    }

    private bool IsVariableSet(string name)
    {
        return !string.IsNullOrEmpty(environment.GetVariable(name));
    }
}

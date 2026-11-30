using Spectre.Console;

namespace SlnfGen.Cli.Host;

/// <summary>
/// Reads the console and the environment to decide whether animations may be drawn. Each rule is one line, so that a
/// reader can check the policy against the specification at a glance.
/// </summary>
internal sealed class ConsoleCapabilities(IAnsiConsole console, ICliEnvironment environment) : IConsoleCapabilities
{
    private const string ContinuousIntegrationVariable = "CI";
    private const string NoColorVariable = "NO_COLOR";

    /// <summary>
    /// Decides whether spinners and progress bars may be drawn.
    /// </summary>
    /// <param name="noAnimationFlag">True when the user passed --no-animation.</param>
    /// <param name="jsonOutput">True when the output format is JSON.</param>
    /// <param name="quiet">True when the user passed --quiet.</param>
    /// <returns>True only for an interactive, ANSI-capable console without CI or NO_COLOR set.</returns>
    public bool AllowsAnimation(bool noAnimationFlag, bool jsonOutput, bool quiet)
    {
        if (noAnimationFlag || jsonOutput || quiet)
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

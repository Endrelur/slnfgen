using Spectre.Console.Cli;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Keeps the settings that the framework parsed for the command of a run, so that tests can check the options it understood.
/// </summary>
internal sealed class SettingsRecorder : ICommandInterceptor
{
    /// <summary>
    /// Gets the settings of the command that ran, or null when the command line was rejected before a command ran.
    /// </summary>
    public CommandSettings? Settings
    {
        get;
        private set;
    }

    /// <summary>
    /// Records the parsed settings of the command that is about to run.
    /// </summary>
    /// <param name="context">The command context from the framework.</param>
    /// <param name="settings">The parsed settings.</param>
    public void Intercept(CommandContext context, CommandSettings settings)
    {
        Settings = settings;
    }
}

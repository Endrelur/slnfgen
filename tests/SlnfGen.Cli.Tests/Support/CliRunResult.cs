namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Holds what one run of the command application produced: its exit code, the text it printed to the test console, and the
/// settings the framework parsed for the command.
/// </summary>
/// <param name="ExitCode">The exit code the run returned.</param>
/// <param name="Output">The text the run printed to the console.</param>
/// <param name="Settings">The parsed settings of the command that ran, or null when no command ran.</param>
internal sealed record CliRunResult(int ExitCode, string Output, object? Settings);

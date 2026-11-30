namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Holds what a launched slnfgen process returned: its exit code and everything it wrote to each stream.
/// </summary>
/// <param name="ExitCode">The exit code of the process.</param>
/// <param name="StandardOutput">The text the process wrote to standard output.</param>
/// <param name="StandardError">The text the process wrote to standard error.</param>
internal sealed record ProcessOutcome(int ExitCode, string StandardOutput, string StandardError);

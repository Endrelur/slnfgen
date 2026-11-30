namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// Holds what one process run produced: its exit code, the text it wrote to each stream, and how long it took.
/// </summary>
/// <param name="ExitCode">The exit code the process returned.</param>
/// <param name="StandardOutput">Everything the process wrote to standard output.</param>
/// <param name="StandardError">Everything the process wrote to standard error.</param>
/// <param name="Elapsed">The wall time from start to exit.</param>
internal sealed record CliRun(int ExitCode, string StandardOutput, string StandardError, TimeSpan Elapsed);

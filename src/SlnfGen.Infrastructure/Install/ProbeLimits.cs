namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// The limits of one run of a new executable: how long it may take and how much it may print. A real run uses
/// <see cref="Standard"/>, and a test uses shorter limits.
/// </summary>
/// <param name="Timeout">The longest time that the program may run before it is stopped.</param>
/// <param name="MaxOutputBytes">The largest output that is read. A program that prints more is stopped.</param>
internal sealed record ProbeLimits(TimeSpan Timeout, int MaxOutputBytes)
{
    /// <summary>
    /// Gets the limits of a real run: 10 seconds and 4 KiB of output.
    /// </summary>
    public static ProbeLimits Standard { get; } = new(Timeout: TimeSpan.FromSeconds(10), MaxOutputBytes: 4096);
}

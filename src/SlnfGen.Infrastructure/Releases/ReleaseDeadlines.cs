namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// The total time that one request of a release may take, from the start of the request to the last byte of its body. The
/// checksum list and an archive have their own limits. A real run uses <see cref="Standard"/>; a test sets shorter ones.
/// </summary>
/// <param name="Checksums">The time limit for the SHA256SUMS file.</param>
/// <param name="Archive">The time limit for one archive download.</param>
internal sealed record ReleaseDeadlines(TimeSpan Checksums, TimeSpan Archive)
{
    /// <summary>
    /// Gets the limits of a real run: 60 seconds for the checksum list and 300 seconds for an archive.
    /// </summary>
    public static ReleaseDeadlines Standard { get; } = new(Checksums: TimeSpan.FromSeconds(60), Archive: TimeSpan.FromSeconds(300));
}

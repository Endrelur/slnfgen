namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// The limits of one read of a <c>.slnx</c> file. A real read uses <see cref="Standard"/>; a test uses smaller limits so that
/// the cap is reached with a small file.
/// </summary>
/// <param name="MaxProjects">The largest number of Project elements that are read from one file.</param>
/// <param name="MaxPathLength">The longest Path attribute that is read, in characters.</param>
internal sealed record SlnxReadLimits(int MaxProjects, int MaxPathLength)
{
    /// <summary>
    /// Gets the limits of a real read: 200,000 projects, and paths of 4,096 characters.
    /// </summary>
    public static SlnxReadLimits Standard { get; } = new(MaxProjects: 200_000, MaxPathLength: 4096);
}

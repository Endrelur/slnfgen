namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Holds the largest size of each kind of input file, so that a limit is changed in one place and each limit is named
/// for the files it applies to.
/// </summary>
internal static class FileSizeLimits
{
    /// <summary>
    /// The largest configuration file or filter file that slnfgen reads, in bytes (10 MB).
    /// </summary>
    public const long ConfigAndFilterBytes = 10L * 1024 * 1024;

    /// <summary>
    /// The largest imported file that slnfgen reads, in bytes (10 MB): a Directory.Build file, or a file that one imports.
    /// A build file is small, so a larger one is refused before it is parsed.
    /// </summary>
    public const long ImportedFileBytes = 10L * 1024 * 1024;

    /// <summary>
    /// The largest solution file or project file that slnfgen reads, in bytes (100 MB).
    /// </summary>
    public const long SolutionAndProjectBytes = 100L * 1024 * 1024;
}

namespace SlnfGen.Application.Update;

/// <summary>
/// The size limits of an update. A download that is larger than a limit fails, so that a faulty or hostile server cannot fill
/// the disk or the memory.
/// </summary>
internal static class UpdateLimits
{
    private const long Mebibyte = 1024L * 1024L;

    /// <summary>
    /// The largest SHA256SUMS file that is accepted.
    /// </summary>
    public const long MaxChecksumBytes = Mebibyte;

    /// <summary>
    /// The largest archive that is downloaded.
    /// </summary>
    public const long MaxArchiveBytes = 200 * Mebibyte;

    /// <summary>
    /// The largest uncompressed size of the executable inside an archive.
    /// </summary>
    public const long MaxExecutableBytes = 300 * Mebibyte;
}

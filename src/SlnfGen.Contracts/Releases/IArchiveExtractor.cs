using SlnfGen.Contracts.Files;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Releases;

/// <summary>
/// Takes the slnfgen executable out of a release archive. It reads only the executable entry, and refuses an archive whose
/// entries are unsafe.
/// </summary>
public interface IArchiveExtractor
{
    /// <summary>
    /// Extracts the executable of a platform into a new temporary file in a folder.
    /// </summary>
    /// <param name="archivePath">The archive file, in the format of its platform.</param>
    /// <param name="platform">The platform, which names the executable and the archive format.</param>
    /// <param name="destinationDirectory">The folder that receives the temporary file. It must be the folder of the executable being replaced.</param>
    /// <param name="maxBytes">The largest uncompressed size that the executable may have.</param>
    /// <returns>The temporary file with the executable, or a failure. A failure leaves no file behind.</returns>
    Result<TemporaryFile> ExtractExecutable(
        string archivePath,
        ReleasePlatform platform,
        string destinationDirectory,
        long maxBytes);
}

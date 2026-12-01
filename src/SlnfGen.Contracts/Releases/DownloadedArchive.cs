using SlnfGen.Contracts.Files;

namespace SlnfGen.Contracts.Releases;

/// <summary>
/// An archive that a release feed downloaded, with the SHA-256 digest of the bytes that were written.
/// </summary>
/// <param name="File">The temporary file. Disposing it removes the file.</param>
/// <param name="Sha256Hex">The SHA-256 digest of the file, in lower-case hexadecimal.</param>
public sealed record DownloadedArchive(TemporaryFile File, string Sha256Hex);

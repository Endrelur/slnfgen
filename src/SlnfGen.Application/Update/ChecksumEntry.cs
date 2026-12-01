namespace SlnfGen.Application.Update;

/// <summary>
/// One line of a release's SHA256SUMS file: the expected digest of one file.
/// </summary>
/// <param name="FileName">The file name as the release lists it.</param>
/// <param name="Sha256Hex">The expected SHA-256 digest, in lower-case hexadecimal.</param>
internal sealed record ChecksumEntry(string FileName, string Sha256Hex);

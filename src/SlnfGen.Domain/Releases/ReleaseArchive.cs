using SlnfGen.Domain.Versions;

namespace SlnfGen.Domain.Releases;

/// <summary>
/// An archive of a release, read from its file name: the version and the platform the archive is built for.
/// </summary>
/// <param name="FileName">The file name, such as <c>slnfgen-0.2.0-linux-x64.tar.gz</c>.</param>
/// <param name="Version">The version of slnfgen in the archive.</param>
/// <param name="Platform">The platform the archive is built for.</param>
public sealed record ReleaseArchive(string FileName, SemanticVersion Version, ReleasePlatform Platform);

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// One entry of a zip archive for a test.
/// </summary>
/// <param name="Name">The entry name, which may be crafted.</param>
/// <param name="Content">The file bytes.</param>
internal sealed record ZipItem(string Name, byte[] Content);

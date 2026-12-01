namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// One entry of a zip archive for a test.
/// </summary>
/// <param name="Name">The entry name, which may be crafted.</param>
/// <param name="Content">The file bytes.</param>
/// <param name="ExternalAttributes">The external attributes. The high 16 bits hold a Unix mode, such as 0xA1FF &lt;&lt; 16 for a link.</param>
internal sealed record ZipItem(string Name, byte[] Content, int ExternalAttributes = 0);

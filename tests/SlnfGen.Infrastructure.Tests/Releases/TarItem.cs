using System.Formats.Tar;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// One entry of a tar archive for a test.
/// </summary>
/// <param name="Name">The entry name, which may be crafted.</param>
/// <param name="Content">The file bytes, or null for an entry without data.</param>
/// <param name="Type">The entry type, such as a regular file or a link.</param>
/// <param name="LinkName">The target of a link.</param>
internal sealed record TarItem(string Name, byte[]? Content = null, TarEntryType Type = TarEntryType.RegularFile, string? LinkName = null);

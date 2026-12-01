using System.Formats.Tar;
using System.IO.Compression;

namespace SlnfGen.Infrastructure.Tests.Releases;

/// <summary>
/// Writes release-style archives for the extractor tests, including the crafted ones that must be refused.
/// </summary>
internal static class ArchiveFixtures
{
    /// <summary>
    /// Writes a gzip-compressed tar archive with the given entries.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="items">The entries, in order.</param>
    public static void WriteTarGz(string path, params TarItem[] items)
    {
        using FileStream file = File.Create(path);
        using var gzip = new GZipStream(file, CompressionLevel.Fastest);
        using var writer = new TarWriter(gzip, TarEntryFormat.Ustar, leaveOpen: false);
        foreach (TarItem item in items)
        {
            var entry = new UstarTarEntry(item.Type, item.Name);
            if (item.LinkName is not null)
            {
                entry.LinkName = item.LinkName;
            }

            if (item.Content is not null)
            {
                using var data = new MemoryStream(item.Content);
                entry.DataStream = data;
                writer.WriteEntry(entry);
                entry.DataStream = null;
            }
            else
            {
                writer.WriteEntry(entry);
            }
        }
    }

    /// <summary>
    /// Writes a zip archive with the given entries.
    /// </summary>
    /// <param name="path">The file to write.</param>
    /// <param name="items">The entries, in order.</param>
    public static void WriteZip(string path, params ZipItem[] items)
    {
        using FileStream file = File.Create(path);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        foreach (ZipItem item in items)
        {
            ZipArchiveEntry entry = zip.CreateEntry(item.Name, CompressionLevel.Fastest);
            entry.ExternalAttributes = item.ExternalAttributes;
            using Stream stream = entry.Open();
            stream.Write(item.Content);
        }
    }

    /// <summary>
    /// Creates bytes that look like an executable of the given size.
    /// </summary>
    /// <param name="size">The number of bytes.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Executable(int size)
    {
        return Enumerable.Range(0, size).Select(index => (byte)(index % 251)).ToArray();
    }
}

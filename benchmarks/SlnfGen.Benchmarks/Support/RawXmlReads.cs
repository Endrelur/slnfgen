using System.Xml;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// Reads project files with bare forward-only XML readers, touching no element except to count it, so that the cost of the
/// XML stream can be separated from the cost of the reference scanner.
/// </summary>
internal static class RawXmlReads
{
    private const int ProductionBufferSize = 4096;

    /// <summary>
    /// Reads every file with the production stream and reader settings.
    /// </summary>
    /// <param name="files">The full paths of the project files.</param>
    /// <returns>The number of element nodes read.</returns>
    public static int WithProductionSettings(string[] files)
    {
        int elements = 0;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            Async = false,
            XmlResolver = null,
        };
        foreach (string file in files)
        {
            using FileStream stream = new(
                file,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                ProductionBufferSize,
                FileOptions.SequentialScan);
            using var reader = XmlReader.Create(stream, settings);
            elements += CountElements(reader);
        }

        return elements;
    }

    /// <summary>
    /// Reads every file with a reader that opens the path itself, so the runtime chooses the stream.
    /// </summary>
    /// <param name="files">The full paths of the project files.</param>
    /// <returns>The number of element nodes read.</returns>
    public static int FromPath(string[] files)
    {
        int elements = 0;
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            XmlResolver = null,
        };
        foreach (string file in files)
        {
            using var reader = XmlReader.Create(file, settings);
            elements += CountElements(reader);
        }

        return elements;
    }

    private static int CountElements(XmlReader reader)
    {
        int elements = 0;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                elements++;
            }
        }

        return elements;
    }
}

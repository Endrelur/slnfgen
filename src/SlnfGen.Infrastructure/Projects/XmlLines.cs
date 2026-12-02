using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Gives the line of the element that an XML reader is on, so that a finding can point at the line it concerns.
/// </summary>
internal static class XmlLines
{
    /// <summary>
    /// Gets the line of the element the reader is on.
    /// </summary>
    /// <param name="reader">The reader, positioned on an element.</param>
    /// <returns>The line number, or 0 when the reader does not keep line information.</returns>
    public static int Of(XmlReader reader)
    {
        return reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo() ? lineInfo.LineNumber : 0;
    }
}

using System.Xml;

namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Gives the reader settings for XML that comes from a user's repository and is not trusted: a DTD is refused, and no
/// external resource is resolved.
/// </summary>
internal static class UntrustedXmlSettings
{
    /// <summary>
    /// Creates the settings for reading an untrusted document synchronously, without comments or insignificant whitespace.
    /// </summary>
    /// <returns>The settings. Each reader gets its own copy.</returns>
    public static XmlReaderSettings Create()
    {
        return new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            Async = false,
            XmlResolver = null,
        };
    }
}

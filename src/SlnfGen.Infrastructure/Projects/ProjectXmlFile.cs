using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Streams the XML of a project file through the scanner. The settings forbid document type declarations and external
/// entities, which keeps the read safe on untrusted project files.
/// </summary>
internal static class ProjectXmlFile
{
    /// <summary>
    /// Streams a project file through the scanner.
    /// </summary>
    /// <param name="stream">The opened project file, read from its start. The caller closes it.</param>
    /// <param name="project">The project the references belong to.</param>
    /// <param name="scanner">Records the references as the file is read.</param>
    /// <returns>The references of the project.</returns>
    public static ProjectReferences Scan(Stream stream, ProjectPath project, ProjectFileScanner scanner)
    {
        using var reader = XmlReader.Create(stream, CreateSettings());
        return scanner.Scan(reader, project);
    }

    private static XmlReaderSettings CreateSettings()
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

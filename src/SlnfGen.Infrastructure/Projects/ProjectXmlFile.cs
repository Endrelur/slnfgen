using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Files;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Opens a project file as a stream that refuses untrusted XML features.
/// </summary>
internal static class ProjectXmlFile
{
    /// <summary>
    /// Streams a project file through the scanner.
    /// </summary>
    /// <param name="stream">The opened project file, read from its start. The caller closes it.</param>
    /// <param name="project">The project the references belong to.</param>
    /// <param name="scanner">Records the references as the file is read.</param>
    /// <returns>The references of the project and the facts that decide its Directory.Build files.</returns>
    public static ProjectScan Scan(Stream stream, ProjectPath project, ProjectFileScanner scanner)
    {
        using var reader = XmlReader.Create(stream, UntrustedXmlSettings.Create());
        return scanner.Scan(reader, project);
    }
}

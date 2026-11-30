using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Opens a project file for streaming. The settings forbid document type declarations and external entities, and the
/// file is opened for a single forward pass, which keeps the read fast and safe on untrusted project files.
/// </summary>
internal static class ProjectXmlFile
{
    private const int ReadBufferSize = 4096;

    /// <summary>
    /// Streams a project file through the scanner.
    /// </summary>
    /// <param name="projectFile">The full path of the project file.</param>
    /// <param name="project">The project the references belong to.</param>
    /// <param name="scanner">Records the references as the file is read.</param>
    /// <returns>The references of the project.</returns>
    public static ProjectReferences Scan(ProjectPath projectFile, ProjectPath project, ProjectFileScanner scanner)
    {
        using FileStream stream = new(
            projectFile.Value,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            ReadBufferSize,
            FileOptions.SequentialScan);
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

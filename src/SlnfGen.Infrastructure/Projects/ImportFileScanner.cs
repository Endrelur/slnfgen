using SlnfGen.Infrastructure.Files;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Reads an imported file: the ProjectReference items outside a Target, and the imports that MSBuild performs without a
/// condition. An element inside a Target is evaluated at build time, so it is not counted.
/// </summary>
internal static class ImportFileScanner
{
    private const string ProjectReferenceElement = "ProjectReference";
    private const string ImportElement = "Import";
    private const string ProjectAttribute = "Project";
    private const string ConditionAttribute = "Condition";
    private const string SdkAttribute = "Sdk";

    /// <summary>
    /// Reads an imported file from its stream with the rules for untrusted XML.
    /// </summary>
    /// <param name="stream">The stream of the file, from its start. The caller closes it.</param>
    /// <returns>What the file holds.</returns>
    public static ImportedFile Read(Stream stream)
    {
        using var reader = XmlReader.Create(stream, UntrustedXmlSettings.Create());
        return Scan(reader);
    }

    private static ImportedFile Scan(XmlReader reader)
    {
        var frames = new ElementFrames();
        var references = new ReferenceTally();
        List<string> imports = [];
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                ReadElement(reader, frames, references, imports);
                frames.Enter(reader);
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                frames.Leave();
            }
        }

        return new ImportedFile(references.Count, references.FirstLine, imports, []);
    }

    private static void ReadElement(XmlReader reader, ElementFrames frames, ReferenceTally references, List<string> imports)
    {
        if (frames.InTarget)
        {
            return;
        }

        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            references.Add(XmlLines.Of(reader));
            return;
        }

        string? project = reader.GetAttribute(ProjectAttribute);
        if (project is not null && string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal)
            && IsPlainImport(reader, frames))
        {
            imports.Add(project);
        }
    }

    /// <summary>
    /// Tells whether an Import element runs for every build: it is not inside a conditional element, and it has no
    /// condition and no SDK of its own.
    /// </summary>
    /// <param name="reader">The reader, positioned on the Import element.</param>
    /// <param name="frames">The open elements that the reader is inside.</param>
    /// <returns>True for an import that is performed without a condition.</returns>
    private static bool IsPlainImport(XmlReader reader, ElementFrames frames)
    {
        return !frames.InConditional
            && reader.GetAttribute(ConditionAttribute) is null
            && reader.GetAttribute(SdkAttribute) is null;
    }

    /// <summary>
    /// Counts the ProjectReference items of a file and keeps the line of the first one.
    /// </summary>
    private sealed class ReferenceTally
    {
        /// <summary>
        /// Gets the number of ProjectReference items.
        /// </summary>
        public int Count
        {
            get;
            private set;
        }

        /// <summary>
        /// Gets the line of the first ProjectReference item, or 0 when there is none.
        /// </summary>
        public int FirstLine
        {
            get;
            private set;
        }

        /// <summary>
        /// Records one ProjectReference item.
        /// </summary>
        /// <param name="line">The line of the item.</param>
        public void Add(int line)
        {
            if (Count == 0)
            {
                FirstLine = line;
            }

            Count++;
        }
    }
}

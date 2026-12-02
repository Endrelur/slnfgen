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
        var imports = new ImportTally();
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

        return new ImportedFile(references.Count, references.FirstLine, imports.Plain, [], imports.Ignored);
    }

    private static void ReadElement(XmlReader reader, ElementFrames frames, ReferenceTally references, ImportTally imports)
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

        if (string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal))
        {
            imports.Read(reader, frames);
        }
    }

    /// <summary>
    /// Counts the Import elements of a file, and keeps the plain ones up to the bound. The elements after the bound are not
    /// read, so a file with millions of them costs no more than one with the bound.
    /// </summary>
    private sealed class ImportTally
    {
        private readonly List<string> plain = [];
        private int seen;

        /// <summary>
        /// Gets the Project text of each plain import that was read, in document order.
        /// </summary>
        public IReadOnlyList<string> Plain => plain;

        /// <summary>
        /// Gets the number of Import elements after the bound, which were not read.
        /// </summary>
        public int Ignored
        {
            get;
            private set;
        }

        /// <summary>
        /// Reads one Import element, or counts it as ignored when the bound is reached.
        /// </summary>
        /// <param name="reader">The reader, positioned on the Import element.</param>
        /// <param name="frames">The open elements that the reader is inside.</param>
        public void Read(XmlReader reader, ElementFrames frames)
        {
            if (seen >= ImportLimits.ImportsPerFile)
            {
                Ignored++;
                return;
            }

            seen++;
            string? project = reader.GetAttribute(ProjectAttribute);
            if (project is not null && IsPlainImport(reader, frames))
            {
                plain.Add(project);
            }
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

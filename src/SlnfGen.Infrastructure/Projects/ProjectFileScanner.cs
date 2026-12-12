using SlnfGen.Domain.Projects;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Finds the reference elements that generation needs.
/// </summary>
internal sealed class ProjectFileScanner(ReferenceResolver resolver)
{
    private const string ProjectReferenceElement = "ProjectReference";
    private const string ImportElement = "Import";
    private const string ProjectElement = "Project";
    private const string ImportedFileReason = "imported file is not scanned for references";
    private const string UpdateOrRemoveReason = "Update and Remove items are not applied";
    private const string MissingIncludeReason = "has no Include attribute";
    private const string ConditionReason = "has a Condition that is not evaluated";

    /// <summary>
    /// Reads every element of a project file in document order.
    /// </summary>
    /// <param name="reader">A forward-only reader positioned before the root element.</param>
    /// <param name="project">The project whose references are read.</param>
    /// <returns>The resolved and unresolved references of the project, and the facts that decide its Directory.Build files.</returns>
    public ProjectScan Scan(XmlReader reader, ProjectPath project)
    {
        ReferenceCollector collector = new();
        ProjectFactsCollector facts = new();
        var frames = new ElementFrames();
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                ReadElement(reader, collector, facts, frames);
                frames.Enter(reader);
            }
            else if (reader.NodeType == XmlNodeType.EndElement)
            {
                frames.Leave();
            }
        }

        return new ProjectScan(collector.Build(project), facts.Build());
    }

    private void ReadElement(XmlReader reader, ReferenceCollector collector, ProjectFactsCollector facts, ElementFrames frames)
    {
        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            ReadProjectReference(reader, collector);
        }
        else if (string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal))
        {
            ReadImport(reader, collector);
            facts.NoteImport(reader, frames.InConditional);
        }
        else if (string.Equals(reader.LocalName, ProjectElement, StringComparison.Ordinal))
        {
            facts.NoteProject(reader);
        }
    }

    private void ReadProjectReference(XmlReader reader, ReferenceCollector collector)
    {
        int line = XmlLines.Of(reader);
        string? include = reader.GetAttribute("Include");
        if (include is null)
        {
            ReadItemWithoutInclude(reader, collector, line);
            return;
        }

        if (reader.GetAttribute("Condition") is not null)
        {
            var conditioned = new UnresolvedReference(
                Include: include,
                Reason: ConditionReason,
                Kind: UnresolvedReferenceKind.Condition,
                Line: line);
            collector.AddUnresolved(conditioned);
        }

        ReferenceResolution resolution = resolver.Resolve(include);
        if (resolution.Target is ProjectPath target)
        {
            collector.AddResolved(target);
        }
        else if (resolution.Skipped is UnresolvedReference skipped)
        {
            collector.AddUnresolved(skipped with
            {
                Line = line
            });
        }
    }

    private static void ReadItemWithoutInclude(XmlReader reader, ReferenceCollector collector, int line)
    {
        string? update = reader.GetAttribute("Update");
        string? remove = reader.GetAttribute("Remove");
        if (update is null && remove is null)
        {
            var missing = new UnresolvedReference(
                Include: string.Empty,
                Reason: MissingIncludeReason,
                Kind: UnresolvedReferenceKind.MissingInclude,
                Line: line);
            collector.AddUnresolved(missing);
            return;
        }

        string itemText = update ?? remove ?? string.Empty;
        var updateOrRemove = new UnresolvedReference(
            Include: itemText,
            Reason: UpdateOrRemoveReason,
            Kind: UnresolvedReferenceKind.UpdateOrRemove,
            Line: line);
        collector.AddUnresolved(updateOrRemove);
    }

    private static void ReadImport(XmlReader reader, ReferenceCollector collector)
    {
        string? importedProject = reader.GetAttribute("Project");
        if (importedProject is not null)
        {
            var imported = new UnresolvedReference(
                Include: importedProject,
                Reason: ImportedFileReason,
                Kind: UnresolvedReferenceKind.Import,
                Line: XmlLines.Of(reader));
            collector.AddUnresolved(imported);
        }
    }
}

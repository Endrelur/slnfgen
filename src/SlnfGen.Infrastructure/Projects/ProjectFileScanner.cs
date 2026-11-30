using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Walks the elements of one project file and records each reference it finds. It handles only the elements that can
/// add edges or need to be reported: project references and imports.
/// </summary>
internal sealed class ProjectFileScanner(ReferenceResolver resolver)
{
    private const string ProjectReferenceElement = "ProjectReference";
    private const string ImportElement = "Import";
    private const string ImportedFileReason = "imported file is not scanned for references";
    private const string UpdateOrRemoveReason = "Update and Remove items are not applied";
    private const string MissingIncludeReason = "has no Include attribute";
    private const string ConditionReason = "has a Condition that is not evaluated";

    /// <summary>
    /// Reads every element of a project file in document order.
    /// </summary>
    /// <param name="reader">A forward-only reader positioned before the root element.</param>
    /// <param name="project">The project whose references are read.</param>
    /// <returns>The resolved and unresolved references of the project.</returns>
    public ProjectReferences Scan(XmlReader reader, ProjectPath project)
    {
        ReferenceCollector collector = new();
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element)
            {
                ReadElement(reader, collector);
            }
        }

        return collector.Build(project);
    }

    private void ReadElement(XmlReader reader, ReferenceCollector collector)
    {
        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            ReadProjectReference(reader, collector);
        }
        else if (string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal))
        {
            ReadImport(reader, collector);
        }
    }

    private void ReadProjectReference(XmlReader reader, ReferenceCollector collector)
    {
        string? include = reader.GetAttribute("Include");
        if (include is null)
        {
            ReadItemWithoutInclude(reader, collector);
            return;
        }

        if (reader.GetAttribute("Condition") is not null)
        {
            var conditioned = new UnresolvedReference(
                Include: include,
                Reason: ConditionReason,
                Kind: UnresolvedReferenceKind.Condition);
            collector.AddUnresolved(conditioned);
        }

        ReferenceResolution resolution = resolver.Resolve(include);
        if (resolution.Target is ProjectPath target)
        {
            collector.AddResolved(target);
        }
        else if (resolution.Skipped is UnresolvedReference skipped)
        {
            collector.AddUnresolved(skipped);
        }
    }

    private static void ReadItemWithoutInclude(XmlReader reader, ReferenceCollector collector)
    {
        string? update = reader.GetAttribute("Update");
        string? remove = reader.GetAttribute("Remove");
        if (update is null && remove is null)
        {
            var missing = new UnresolvedReference(
                Include: string.Empty,
                Reason: MissingIncludeReason,
                Kind: UnresolvedReferenceKind.MissingInclude);
            collector.AddUnresolved(missing);
            return;
        }

        string itemText = update ?? remove ?? string.Empty;
        var updateOrRemove = new UnresolvedReference(
            Include: itemText,
            Reason: UpdateOrRemoveReason,
            Kind: UnresolvedReferenceKind.UpdateOrRemove);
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
                Kind: UnresolvedReferenceKind.Import);
            collector.AddUnresolved(imported);
        }
    }
}

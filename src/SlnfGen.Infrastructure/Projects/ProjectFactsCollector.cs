using System.Xml;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Notes the facts of a project file that decide which Directory.Build files MSBuild imports for it, while the file is read.
/// </summary>
internal sealed class ProjectFactsCollector
{
    private const string SdkAttribute = "Sdk";
    private const string ProjectAttribute = "Project";
    private const string ConditionAttribute = "Condition";
    private const string CommonPropsFile = "Microsoft.Common.props";
    private const string CommonTargetsFile = "Microsoft.Common.targets";

    private readonly List<string> plainImports = [];
    private bool sdkStyle;
    private bool importsCommonProps;
    private bool importsCommonTargets;

    /// <summary>
    /// Notes the root element of a project. A root with an Sdk attribute is SDK-style.
    /// </summary>
    /// <param name="reader">The reader, positioned on the root element.</param>
    public void NoteProject(XmlReader reader)
    {
        if (reader.GetAttribute(SdkAttribute) is not null)
        {
            sdkStyle = true;
        }
    }

    /// <summary>
    /// Notes an Import element. An import with an Sdk attribute makes the project SDK-style, an import of a Microsoft.Common
    /// file is recorded by its file name, and an import that runs without a condition is kept for the walk over imports.
    /// </summary>
    /// <param name="reader">The reader, positioned on the Import element.</param>
    /// <param name="inConditional">True when the element sits inside an element that makes its content conditional.</param>
    public void NoteImport(XmlReader reader, bool inConditional)
    {
        if (reader.GetAttribute(SdkAttribute) is not null)
        {
            sdkStyle = true;
            return;
        }

        string? project = reader.GetAttribute(ProjectAttribute);
        ReadOnlySpan<char> fileName = project is null ? ReadOnlySpan<char>.Empty : FileNameOf(project);
        importsCommonProps |= fileName.Equals(CommonPropsFile, StringComparison.OrdinalIgnoreCase);
        importsCommonTargets |= fileName.Equals(CommonTargetsFile, StringComparison.OrdinalIgnoreCase);
        if (project is not null && !inConditional && reader.GetAttribute(ConditionAttribute) is null)
        {
            plainImports.Add(project);
        }
    }

    /// <summary>
    /// Gets the last segment of an import path, whichever separator the path uses, without copying the path.
    /// </summary>
    /// <param name="project">The Project text of an Import element.</param>
    /// <returns>The file name part of the path.</returns>
    private static ReadOnlySpan<char> FileNameOf(string project)
    {
        int separator = project.LastIndexOfAny(['/', '\\']);
        return project.AsSpan(separator + 1);
    }

    /// <summary>
    /// Produces the facts from everything noted so far.
    /// </summary>
    /// <returns>The facts of the project file.</returns>
    public ProjectFacts Build()
    {
        return new ProjectFacts(
            SdkStyle: sdkStyle,
            ImportsCommonProps: importsCommonProps,
            ImportsCommonTargets: importsCommonTargets,
            PlainImports: plainImports);
    }
}

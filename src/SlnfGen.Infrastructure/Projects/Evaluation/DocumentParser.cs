using SlnfGen.Infrastructure.Files;
using System.Text;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Reads a project or an imported file into statements. Each element is read once; its conditions and values are parsed here, so
/// that each project that evaluates the file only expands them. The reader refuses DTDs and other untrusted XML features.
/// </summary>
internal sealed class DocumentParser
{
    private const string ProjectReferenceElement = "ProjectReference";
    private const string ImportElement = "Import";
    private const string ProjectAttribute = "Project";
    private const string SdkAttribute = "Sdk";
    private const string ConditionAttribute = "Condition";
    private const string IncludeAttribute = "Include";
    private const string UpdateAttribute = "Update";
    private const string RemoveAttribute = "Remove";
    private const string ExcludeAttribute = "Exclude";
    private const char PathSeparatorForward = '/';
    private const char PathSeparatorBack = '\\';
    private const string CommonPropsFile = "Microsoft.Common.props";
    private const string CommonTargetsFile = "Microsoft.Common.targets";
    private const string SdkPropsFile = "Sdk.props";
    private const string SdkTargetsFile = "Sdk.targets";
    private static readonly string[] ExternalProperties =
    [
        "MSBuildToolsPath",
        "MSBuildExtensionsPath",
        "MSBuildBinPath",
        "MSBuildSDKsPath",
        "MSBuildProgramFiles32",
        "MSBuildUserExtensionsPath",
        "VSToolsPath",
    ];

    private int buildTimeReferences;

    /// <summary>
    /// Reads a project file or an imported file.
    /// </summary>
    /// <param name="stream">The file, from its start. The caller closes it.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="isProject">True for a project file. A project with an Sdk attribute gets the SDK imports that come before and
    /// after its body.</param>
    /// <returns>The parsed file.</returns>
    public static ProjectDocument Read(Stream stream, string fullPath, bool isProject)
    {
        using var reader = XmlReader.Create(stream, UntrustedXmlSettings.Create());
        return new DocumentParser().ReadRoot(reader, fullPath, isProject);
    }

    private ProjectDocument ReadRoot(XmlReader reader, string fullPath, bool isProject)
    {
        List<Statement> body = [];
        bool sdkRoot = false;
        if (reader.MoveToContent() == XmlNodeType.Element)
        {
            sdkRoot = reader.GetAttribute(SdkAttribute) is not null;
            ReadBody(reader, Scope.Statements, body);
        }

        if (isProject && sdkRoot)
        {
            body.Insert(0, new ImportStatement(Kind: ImportKind.CommonProps, Project: Template.Literal(string.Empty), Condition: null, Line: 0));
            body.Add(new ImportStatement(Kind: ImportKind.CommonTargets, Project: Template.Literal(string.Empty), Condition: null, Line: 0));
        }

        return new ProjectDocument(fullPath, body, buildTimeReferences);
    }

    /// <summary>
    /// Reads the children of the element the reader is on, until the element's end tag. The reader leaves on that end tag, or on
    /// the element itself when it is empty. Each child is handled by its scope.
    /// </summary>
    private void ReadBody(XmlReader reader, Scope scope, List<Statement> into)
    {
        if (reader.IsEmptyElement)
        {
            return;
        }

        int depth = reader.Depth;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
            {
                return;
            }

            if (reader.NodeType == XmlNodeType.Element && reader.Depth == depth + 1)
            {
                ReadChild(reader, scope, into);
            }
        }
    }

    private void ReadChild(XmlReader reader, Scope scope, List<Statement> into)
    {
        switch (scope)
        {
            case Scope.Statements:
                ReadStatement(reader, into);
                break;
            case Scope.Properties:
                into.Add(ReadProperty(reader));
                break;
            case Scope.Items:
                ReadItemOrSkip(reader, into);
                break;
            case Scope.Imports:
                ReadImportOrSkip(reader, into);
                break;
            case Scope.Build:
                ReadBuildChild(reader);
                break;
            default:
                ReadBody(reader, Scope.Ignored, into);
                break;
        }
    }

    private void ReadStatement(XmlReader reader, List<Statement> into)
    {
        string name = reader.LocalName;
        if (string.Equals(name, "PropertyGroup", StringComparison.Ordinal))
        {
            into.Add(ReadBlock(reader, BlockKind.Properties));
        }
        else if (string.Equals(name, "ItemGroup", StringComparison.Ordinal))
        {
            into.Add(ReadBlock(reader, BlockKind.Items));
        }
        else if (string.Equals(name, "ImportGroup", StringComparison.Ordinal))
        {
            into.Add(ReadBlock(reader, BlockKind.Imports));
        }
        else if (string.Equals(name, ImportElement, StringComparison.Ordinal))
        {
            into.Add(ReadImport(reader));
        }
        else if (string.Equals(name, "Choose", StringComparison.Ordinal))
        {
            into.Add(ReadChoose(reader));
        }
        else if (string.Equals(name, ProjectReferenceElement, StringComparison.Ordinal))
        {
            into.Add(ReadItem(reader));
        }
        else if (string.Equals(name, "Target", StringComparison.Ordinal))
        {
            ReadBody(reader, Scope.Build, []);
        }
        else
        {
            ReadBody(reader, Scope.Ignored, []);
        }
    }

    private void ReadItemOrSkip(XmlReader reader, List<Statement> into)
    {
        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            into.Add(ReadItem(reader));
        }
        else
        {
            ReadBody(reader, Scope.Ignored, []);
        }
    }

    private void ReadImportOrSkip(XmlReader reader, List<Statement> into)
    {
        if (string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal))
        {
            into.Add(ReadImport(reader));
        }
        else
        {
            ReadBody(reader, Scope.Ignored, []);
        }
    }

    private void ReadBuildChild(XmlReader reader)
    {
        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            buildTimeReferences++;
            ReadBody(reader, Scope.Ignored, []);
        }
        else
        {
            ReadBody(reader, Scope.Build, []);
        }
    }

    private BlockStatement ReadBlock(XmlReader reader, BlockKind kind)
    {
        int line = XmlLines.Of(reader);
        ConditionNode? condition = ConditionOf(reader);
        List<Statement> body = [];
        ReadBody(reader, ScopeOf(kind), body);
        return new BlockStatement(kind, condition, body, line);
    }

    private static PropertyStatement ReadProperty(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        ConditionNode? condition = ConditionOf(reader);
        string name = reader.LocalName;
        string text = ReadText(reader).Trim();
        return new PropertyStatement(name, TemplateParser.Parse(text), condition, line);
    }

    private ItemStatement ReadItem(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        ConditionNode? condition = ConditionOf(reader);
        string? include = reader.GetAttribute(IncludeAttribute);
        string? update = reader.GetAttribute(UpdateAttribute);
        string? remove = reader.GetAttribute(RemoveAttribute);
        string? exclude = reader.GetAttribute(ExcludeAttribute);
        ItemAction action = ActionOf(include, update, remove);
        string? valueText = action switch
        {
            ItemAction.Include => include,
            ItemAction.Update => update,
            ItemAction.Remove => remove,
            _ => null,
        };
        Template? value = valueText is null ? null : TemplateParser.Parse(valueText.Trim());
        Template? excluded = exclude is null ? null : TemplateParser.Parse(exclude.Trim());
        ReadBody(reader, Scope.Ignored, []);
        return new ItemStatement(action, value, excluded, condition, line);
    }

    private ImportStatement ReadImport(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        string project = reader.GetAttribute(ProjectAttribute) ?? string.Empty;
        string? sdk = reader.GetAttribute(SdkAttribute);
        ConditionNode? condition = ConditionOf(reader);
        ReadBody(reader, Scope.Ignored, []);
        return new ImportStatement(KindOf(project, sdk), TemplateParser.Parse(project.Trim()), condition, line);
    }

    private ChooseStatement ReadChoose(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        List<Branch> whens = [];
        List<Statement>? otherwise = null;
        if (!reader.IsEmptyElement)
        {
            int depth = reader.Depth;
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
                {
                    break;
                }

                if (reader.NodeType == XmlNodeType.Element && reader.Depth == depth + 1)
                {
                    otherwise = ReadBranch(reader, whens, otherwise);
                }
            }
        }

        return new ChooseStatement(whens, otherwise, line);
    }

    private List<Statement>? ReadBranch(XmlReader reader, List<Branch> whens, List<Statement>? otherwise)
    {
        if (string.Equals(reader.LocalName, "When", StringComparison.Ordinal))
        {
            ConditionNode? condition = ConditionOf(reader);
            List<Statement> body = [];
            ReadBody(reader, Scope.Statements, body);
            whens.Add(new Branch(condition, body));
            return otherwise;
        }

        if (string.Equals(reader.LocalName, "Otherwise", StringComparison.Ordinal))
        {
            List<Statement> body = [];
            ReadBody(reader, Scope.Statements, body);
            return body;
        }

        ReadBody(reader, Scope.Ignored, []);
        return otherwise;
    }

    private static string ReadText(XmlReader reader)
    {
        if (reader.IsEmptyElement)
        {
            return string.Empty;
        }

        StringBuilder text = new();
        int depth = reader.Depth;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
            {
                break;
            }

            if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace
                or XmlNodeType.SignificantWhitespace)
            {
                text.Append(reader.Value);
            }
        }

        return text.ToString();
    }

    private static ConditionNode? ConditionOf(XmlReader reader)
    {
        string? condition = reader.GetAttribute(ConditionAttribute);
        if (condition is null || condition.Trim().Length == 0)
        {
            return null;
        }

        return ConditionParser.Parse(condition);
    }

    private static ItemAction ActionOf(string? include, string? update, string? remove)
    {
        if (include is not null)
        {
            return ItemAction.Include;
        }

        if (update is not null)
        {
            return ItemAction.Update;
        }

        return remove is not null ? ItemAction.Remove : ItemAction.Missing;
    }

    private static ImportKind KindOf(string project, string? sdk)
    {
        string fileName = FileNameOf(project);
        if (fileName.Equals(CommonPropsFile, StringComparison.OrdinalIgnoreCase))
        {
            return ImportKind.CommonProps;
        }

        if (fileName.Equals(CommonTargetsFile, StringComparison.OrdinalIgnoreCase))
        {
            return ImportKind.CommonTargets;
        }

        if (sdk is not null)
        {
            return SdkKindOf(fileName);
        }

        return IsExternalPath(project) ? ImportKind.External : ImportKind.File;
    }

    private static ImportKind SdkKindOf(string fileName)
    {
        if (fileName.Equals(SdkPropsFile, StringComparison.OrdinalIgnoreCase))
        {
            return ImportKind.CommonProps;
        }

        return fileName.Equals(SdkTargetsFile, StringComparison.OrdinalIgnoreCase) ? ImportKind.CommonTargets : ImportKind.External;
    }

    private static bool IsExternalPath(string project)
    {
        string text = project.TrimStart();
        foreach (string property in ExternalProperties)
        {
            if (text.StartsWith("$(" + property + ")", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string FileNameOf(string project)
    {
        int separator = project.LastIndexOfAny([PathSeparatorForward, PathSeparatorBack]);
        return project[(separator + 1)..].Trim();
    }

    private static Scope ScopeOf(BlockKind kind)
    {
        return kind switch
        {
            BlockKind.Properties => Scope.Properties,
            BlockKind.Items => Scope.Items,
            _ => Scope.Imports,
        };
    }

    /// <summary>
    /// The kinds of element content that the reader handles in one way.
    /// </summary>
    private enum Scope
    {
        Statements,
        Properties,
        Items,
        Imports,
        Build,
        Ignored,
    }
}

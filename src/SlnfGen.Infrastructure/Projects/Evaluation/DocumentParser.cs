using SlnfGen.Infrastructure.Files;
using System.Text;
using System.Xml;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Reads a project or an imported file into statements, in one forward pass. Only what the evaluator can act on is kept: property
/// groups, ProjectReference items, imports and Choose elements. Other items, target bodies and metadata are skipped without
/// building text for them, and values and conditions are kept as written, so that only those the evaluator needs are parsed.
/// The reader refuses DTDs and other untrusted XML features.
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
    private const string SdkElement = "Sdk";
    private const string NameAttribute = "Name";
    private const string VersionAttribute = "Version";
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

    private int importsSeen;
    private int importsIgnored;
    private List<SdkReference>? sdkElements;

    /// <summary>
    /// Reads a project file or an imported file.
    /// </summary>
    /// <param name="stream">The file, from its start. The caller closes it.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="isProject">True for a project file. A project with an Sdk attribute gets the SDK imports that come before and
    /// after its body.</param>
    /// <param name="names">The name tables the reader borrows.</param>
    /// <returns>The parsed file.</returns>
    public static ProjectDocument Read(Stream stream, string fullPath, bool isProject, XmlNamePool names)
    {
        XmlNameTable table = names.Rent();
        try
        {
            XmlReaderSettings settings = UntrustedXmlSettings.Create();
            settings.NameTable = table;
            using var reader = XmlReader.Create(stream, settings);
            return new DocumentParser().ReadRoot(reader, fullPath, isProject);
        }
        finally
        {
            names.Return(table);
        }
    }

    private ProjectDocument ReadRoot(XmlReader reader, string fullPath, bool isProject)
    {
        // The count of the statements of the file, so that the imports beyond the bound are skipped while the file is read.
        List<Statement> body = [];
        string? sdkText = null;
        if (reader.MoveToContent() == XmlNodeType.Element)
        {
            sdkText = reader.GetAttribute(SdkAttribute);
            ReadChildren(reader, body, ReadStatement);
        }

        if (isProject && (sdkText is not null || sdkElements is not null))
        {
            AddSdkImports(body, SdksOf(sdkText));
        }

        return new ProjectDocument(fullPath, body, importsIgnored);
    }

    /// <summary>
    /// Adds the imports that a project's SDKs imply: the Sdk.props of each SDK before the body and the Sdk.targets of each after it,
    /// in the order the SDKs are named. A project with one SDK gets one import of each kind, as before SDKs were read.
    /// </summary>
    private static void AddSdkImports(List<Statement> body, List<SdkReference> sdks)
    {
        if (sdks.Count == 0)
        {
            body.Insert(0, new ImportStatement(Kind: ImportKind.CommonProps, ProjectText: string.Empty, ConditionText: null, Line: 0));
            body.Add(new ImportStatement(Kind: ImportKind.CommonTargets, ProjectText: string.Empty, ConditionText: null, Line: 0));
            return;
        }

        for (int index = 0; index < sdks.Count; index++)
        {
            body.Insert(index, new ImportStatement(ImportKind.CommonProps, string.Empty, ConditionText: null, Line: 0, Sdk: sdks[index]));
        }

        foreach (SdkReference sdk in sdks)
        {
            body.Add(new ImportStatement(ImportKind.CommonTargets, string.Empty, ConditionText: null, Line: 0, Sdk: sdk));
        }
    }

    private List<SdkReference> SdksOf(string? sdkText)
    {
        List<SdkReference> sdks = [];
        if (sdkText is not null)
        {
            foreach (string part in sdkText.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                sdks.Add(SdkReference.Parse(part, versionAttribute: null));
            }
        }

        if (sdkElements is not null)
        {
            sdks.AddRange(sdkElements);
        }

        return sdks;
    }

    /// <summary>
    /// Hands each child element of the element the reader is on to a reader of children. Each reader of children leaves the
    /// reader on the node after its element, so that the loop never skips a sibling. The loop leaves the reader on the node after
    /// the parent element.
    /// </summary>
    private static void ReadChildren(XmlReader reader, List<Statement> into, Action<XmlReader, List<Statement>> readChild)
    {
        if (reader.IsEmptyElement)
        {
            reader.Read();
            return;
        }

        int depth = reader.Depth;
        reader.Read();
        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
            {
                reader.Read();
                return;
            }

            if (reader.NodeType == XmlNodeType.Element)
            {
                readChild(reader, into);
            }
            else
            {
                reader.Read();
            }
        }
    }

    private void ReadStatement(XmlReader reader, List<Statement> into)
    {
        string name = reader.LocalName;
        if (string.Equals(name, "PropertyGroup", StringComparison.Ordinal))
        {
            AddBlock(reader, into, BlockKind.Properties, ReadProperty);
        }
        else if (string.Equals(name, "ItemGroup", StringComparison.Ordinal))
        {
            AddBlock(reader, into, BlockKind.Items, ReadItemOrSkip);
        }
        else if (string.Equals(name, "ImportGroup", StringComparison.Ordinal))
        {
            AddBlock(reader, into, BlockKind.Imports, ReadImportOrSkip);
        }
        else if (string.Equals(name, ImportElement, StringComparison.Ordinal))
        {
            AddImport(reader, into);
        }
        else if (string.Equals(name, "Choose", StringComparison.Ordinal))
        {
            into.Add(ReadChoose(reader));
        }
        else if (string.Equals(name, ProjectReferenceElement, StringComparison.Ordinal))
        {
            into.Add(ReadItem(reader, itemName: null));
        }
        else
        {
            if (reader.Depth == 1 && string.Equals(name, SdkElement, StringComparison.Ordinal)
                && reader.GetAttribute(NameAttribute) is { } sdkName)
            {
                // An Sdk element of the Project element adds the SDK's imports, as an SDK in the Sdk attribute does.
                (sdkElements ??= []).Add(SdkReference.Parse(sdkName, reader.GetAttribute(VersionAttribute)));
            }

            reader.Skip();
        }
    }

    /// <summary>
    /// Reads a group and keeps it only when it holds a statement, because an empty group can change nothing the evaluator reports.
    /// </summary>
    private static void AddBlock(
        XmlReader reader,
        List<Statement> into,
        BlockKind kind,
        Action<XmlReader, List<Statement>> readChild)
    {
        int line = XmlLines.Of(reader);
        string? condition = ConditionOf(reader);
        List<Statement> body = [];
        ReadChildren(reader, body, readChild);
        if (body.Count > 0)
        {
            into.Add(new BlockStatement(kind, condition, body, line));
        }
    }

    private static void ReadProperty(XmlReader reader, List<Statement> into)
    {
        int line = XmlLines.Of(reader);
        string? condition = ConditionOf(reader);
        string name = reader.LocalName;
        string text = ReadText(reader).Trim();
        into.Add(new PropertyStatement(name, text, condition, line));
    }

    private static void ReadItemOrSkip(XmlReader reader, List<Statement> into)
    {
        if (string.Equals(reader.LocalName, ProjectReferenceElement, StringComparison.Ordinal))
        {
            into.Add(ReadItem(reader, itemName: null));
        }
        else if (reader.GetAttribute(IncludeAttribute) is not null || reader.GetAttribute(RemoveAttribute) is not null)
        {
            // A named item is kept for its Include or Remove, which change what a list holds; an Update never does.
            into.Add(ReadItem(reader, reader.LocalName));
        }
        else
        {
            reader.Skip();
        }
    }

    /// <summary>
    /// Reads an Import element, or skips it and counts it when the file already holds the most that are read.
    /// </summary>
    private void AddImport(XmlReader reader, List<Statement> into)
    {
        if (importsSeen >= ImportLimits.ImportsPerFile)
        {
            importsIgnored++;
            reader.Skip();
            return;
        }

        importsSeen++;
        into.Add(ReadImport(reader));
    }

    private void ReadImportOrSkip(XmlReader reader, List<Statement> into)
    {
        if (string.Equals(reader.LocalName, ImportElement, StringComparison.Ordinal))
        {
            AddImport(reader, into);
        }
        else
        {
            reader.Skip();
        }
    }

    private static ItemStatement ReadItem(XmlReader reader, string? itemName)
    {
        int line = XmlLines.Of(reader);
        string? condition = ConditionOf(reader);
        string? include = reader.GetAttribute(IncludeAttribute);
        string? update = include is null ? reader.GetAttribute(UpdateAttribute) : null;
        string? remove = include is null && update is null ? reader.GetAttribute(RemoveAttribute) : null;
        string? exclude = reader.GetAttribute(ExcludeAttribute);
        ItemAction action = ActionOf(include, update, remove);
        string? valueText = action switch
        {
            ItemAction.Include => include,
            ItemAction.Update => update,
            ItemAction.Remove => remove,
            _ => null,
        };
        reader.Skip();
        return new ItemStatement(action, valueText?.Trim(), exclude?.Trim(), condition, line, itemName);
    }

    private static ImportStatement ReadImport(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        string project = reader.GetAttribute(ProjectAttribute) ?? string.Empty;
        string? sdk = reader.GetAttribute(SdkAttribute);
        string? condition = ConditionOf(reader);
        ImportKind kind = KindOf(project, sdk);
        SdkReference? reference = sdk is not null && kind is ImportKind.CommonProps or ImportKind.CommonTargets
            ? SdkReference.Parse(sdk, reader.GetAttribute(VersionAttribute))
            : null;
        reader.Skip();
        return new ImportStatement(kind, project.Trim(), condition, line, reference);
    }

    private ChooseStatement ReadChoose(XmlReader reader)
    {
        int line = XmlLines.Of(reader);
        List<Branch> whens = [];
        BranchCollector collector = new(this, whens);
        ReadChildren(reader, [], collector.ReadBranch);
        return new ChooseStatement(whens, collector.Otherwise, line);
    }

    /// <summary>
    /// Reads the text of an element, including the text of any element inside it, and leaves the reader after the element. A
    /// value with one text node, the common case, is returned without copying it again.
    /// </summary>
    private static string ReadText(XmlReader reader)
    {
        if (reader.IsEmptyElement)
        {
            reader.Read();
            return string.Empty;
        }

        string? single = null;
        StringBuilder? joined = null;
        int depth = reader.Depth;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == depth)
            {
                reader.Read();
                break;
            }

            if (reader.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace
                or XmlNodeType.SignificantWhitespace)
            {
                if (single is null)
                {
                    single = reader.Value;
                }
                else
                {
                    joined ??= new StringBuilder(single);
                    joined.Append(reader.Value);
                }
            }
        }

        return joined?.ToString() ?? single ?? string.Empty;
    }

    private static string? ConditionOf(XmlReader reader)
    {
        string? condition = reader.GetAttribute(ConditionAttribute);
        if (condition is null || condition.AsSpan().Trim().Length == 0)
        {
            return null;
        }

        return condition;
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
        ReadOnlySpan<char> fileName = FileNameOf(project);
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

    private static ImportKind SdkKindOf(ReadOnlySpan<char> fileName)
    {
        if (fileName.Equals(SdkPropsFile, StringComparison.OrdinalIgnoreCase))
        {
            return ImportKind.CommonProps;
        }

        return fileName.Equals(SdkTargetsFile, StringComparison.OrdinalIgnoreCase) ? ImportKind.CommonTargets : ImportKind.External;
    }

    /// <summary>
    /// Tells whether an import path starts with a property of MSBuild's own folders, written as $(Name), without building the
    /// text of each candidate.
    /// </summary>
    private static bool IsExternalPath(string project)
    {
        ReadOnlySpan<char> text = project.AsSpan().TrimStart();
        if (!text.StartsWith("$(", StringComparison.Ordinal))
        {
            return false;
        }

        ReadOnlySpan<char> name = text[2..];
        foreach (string property in ExternalProperties)
        {
            if (name.Length > property.Length
                && name.StartsWith(property, StringComparison.OrdinalIgnoreCase)
                && name[property.Length] == ')')
            {
                return true;
            }
        }

        return false;
    }

    private static ReadOnlySpan<char> FileNameOf(string project)
    {
        int separator = project.LastIndexOfAny([PathSeparatorForward, PathSeparatorBack]);
        return project.AsSpan(separator + 1).Trim();
    }

    /// <summary>
    /// Collects the branches of one Choose: each When with its condition, and the Otherwise body.
    /// </summary>
    /// <param name="parser">The parser, which reads the statements of each branch.</param>
    /// <param name="whens">The When branches, in document order.</param>
    private sealed class BranchCollector(DocumentParser parser, List<Branch> whens)
    {
        /// <summary>
        /// Gets the statements of the Otherwise branch, or null when there is none.
        /// </summary>
        public List<Statement>? Otherwise
        {
            get;
            private set;
        }

        /// <summary>
        /// Reads one child of a Choose and leaves the reader after it. A child that is not a branch is skipped.
        /// </summary>
        /// <param name="reader">The reader, on the child element.</param>
        /// <param name="unused">Not used: the branches are collected here, not as statements.</param>
        public void ReadBranch(XmlReader reader, List<Statement> unused)
        {
            if (string.Equals(reader.LocalName, "When", StringComparison.Ordinal))
            {
                string? condition = ConditionOf(reader);
                List<Statement> body = [];
                ReadChildren(reader, body, parser.ReadStatement);
                whens.Add(new Branch(condition, body));
                return;
            }

            if (string.Equals(reader.LocalName, "Otherwise", StringComparison.Ordinal))
            {
                List<Statement> body = [];
                ReadChildren(reader, body, parser.ReadStatement);
                Otherwise = body;
                return;
            }

            reader.Skip();
        }
    }
}

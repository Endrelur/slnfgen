using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using System.Xml;

namespace SlnfGen.Infrastructure.Solutions;

/// <summary>
/// Reads the project paths of a <c>.slnx</c> file with an XML reader that slnfgen owns. A project of a type that the
/// solution library does not know is listed like any other, because the type is not read. The reader takes the Project
/// elements directly under the Solution element and under its direct Folder elements, in document order, and skips every
/// other element with its content, as the library does.
/// </summary>
internal sealed class SlnxProjectReader(XmlReader reader, BoundaryFailure failure, SlnxReadLimits limits)
{
    private const string SolutionDescription = "Solution file";
    private const string RootElement = "Solution";
    private const string FolderElement = "Folder";
    private const string ProjectElement = "Project";
    private const string PathAttribute = "Path";
    private const string NameAttribute = "Name";

    // A solution nests a few levels at most. The limit keeps a skipped element from being read without end.
    private const int MaxNestingDepth = 64;

    private readonly List<SolutionEntry> projectPaths = [];
    private readonly HashSet<ProjectPath> listedPaths = [];

    // The project names that each solution folder holds, by folder path. The empty path is the root of the solution.
    private readonly Dictionary<string, HashSet<string>> namesByFolder = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> folderPaths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Reads the projects of a <c>.slnx</c> file. The file is checked and opened through BoundedFileReader, so a device, a
    /// pipe, a folder or a file above the size limit is refused before it is read.
    /// </summary>
    /// <param name="fullPath">The full path of the solution file.</param>
    /// <returns>The entries in document order, or a failure that names the file and the line.</returns>
    public static Result<IReadOnlyList<SolutionEntry>> ReadFile(string fullPath)
    {
        return ReadFile(fullPath, SlnxReadLimits.Standard);
    }

    /// <summary>
    /// Reads the projects of a <c>.slnx</c> file with the given limits. A file that passes a limit is refused with the limit
    /// and the line, so that a file with millions of entries cannot take the memory and the time of a run.
    /// </summary>
    /// <param name="fullPath">The full path of the solution file.</param>
    /// <param name="limits">The largest number of projects and the longest path that are read.</param>
    /// <returns>The entries in document order, or a failure that names the file, the limit and the line.</returns>
    public static Result<IReadOnlyList<SolutionEntry>> ReadFile(string fullPath, SlnxReadLimits limits)
    {
        BoundaryFailure failure = new(ErrorCode.SolutionUnreadable, fullPath, SolutionDescription);
        Result<Result<IReadOnlyList<SolutionEntry>>> outcome = BoundedFileReader.Read(
            fullPath,
            FileSizeLimits.SolutionAndProjectBytes,
            failure,
            stream => ReadStream(stream, failure, limits));
        return outcome.Bind(read => read);
    }

    private static Result<IReadOnlyList<SolutionEntry>> ReadStream(Stream stream, BoundaryFailure failure, SlnxReadLimits limits)
    {
        using var xml = XmlReader.Create(stream, CreateSettings());
        return new SlnxProjectReader(xml, failure, limits).ReadSolution();
    }

    // The DTD is parsed far enough to show its DOCTYPE node, and the reader refuses it there, with its line. The parser's
    // own refusal names no line. Nothing after the DOCTYPE is read, so no entity is declared or expanded, and the resolver
    // is null, so no file outside the solution is opened.
    private static XmlReaderSettings CreateSettings()
    {
        XmlReaderSettings settings = UntrustedXmlSettings.Create();
        settings.DtdProcessing = DtdProcessing.Parse;
        return settings;
    }

    private Result<IReadOnlyList<SolutionEntry>> ReadSolution()
    {
        Result root = MoveToRootElement();
        if (root.TryGetError(out Error rootError))
        {
            return Result.Failure<IReadOnlyList<SolutionEntry>>(rootError);
        }

        if (!IsNamed(RootElement))
        {
            return failure.Fail<IReadOnlyList<SolutionEntry>>(
                $"has the root element <{reader.LocalName}> on line {LineOf()}, not <{RootElement}>.");
        }

        Result children = ReadChildren(folderKey: null);
        if (children.TryGetError(out Error error))
        {
            return Result.Failure<IReadOnlyList<SolutionEntry>>(error);
        }

        return Result.Success<IReadOnlyList<SolutionEntry>>(projectPaths);
    }

    /// <summary>
    /// Moves the reader to the root element. A DTD before it is a failure, and so is a document with no element.
    /// </summary>
    private Result MoveToRootElement()
    {
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.DocumentType)
            {
                return Result.Failure(failure.ErrorFor($"has a DTD on line {LineOf()}, which is not allowed."));
            }

            if (reader.NodeType == XmlNodeType.Element)
            {
                return Result.Success();
            }
        }

        return Result.Failure(failure.ErrorFor("has no root element."));
    }

    /// <summary>
    /// Reads the child elements of the element the reader is on, up to the end of that element.
    /// </summary>
    /// <param name="folderKey">The path of the solution folder that the children belong to, or null for the children of the
    /// Solution element. A Folder is entered only from the Solution element, because the library lists no project under a
    /// folder that is nested in another folder.</param>
    private Result ReadChildren(string? folderKey)
    {
        if (reader.IsEmptyElement)
        {
            return Result.Success();
        }

        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement)
            {
                return Result.Success();
            }

            if (reader.NodeType == XmlNodeType.Element)
            {
                Result child = ReadChild(folderKey);
                if (child.IsFailure)
                {
                    return child;
                }
            }
        }

        return Truncated();
    }

    private Result ReadChild(string? folderKey)
    {
        if (IsNamed(ProjectElement))
        {
            return ReadProject(folderKey ?? string.Empty);
        }

        if (folderKey is null && IsNamed(FolderElement))
        {
            return ReadFolder();
        }

        return SkipElement();
    }

    private Result ReadFolder()
    {
        int line = LineOf();
        string? name = reader.GetAttribute(NameAttribute);
        if (string.IsNullOrEmpty(name))
        {
            return Result.Failure(failure.ErrorFor(
                $"has a {FolderElement} without a {NameAttribute} attribute on line {line}."));
        }

        if (!IsFolderPath(name))
        {
            return Result.Failure(failure.ErrorFor(
                $"has a solution folder name '{name}' that is not a path such as '/Libs/' on line {line}."));
        }

        string folderKey = ProjectPath.From(name).Value;
        if (!folderPaths.Add(folderKey))
        {
            return Result.Failure(failure.ErrorFor(
                $"lists the solution folder '{name}' more than once; the second listing is on line {line}."));
        }

        return ReadChildren(folderKey);
    }

    /// <summary>
    /// Tells whether a folder name is a path that starts and ends with one slash and has no empty segment, such as
    /// <c>/Libs/Core/</c>. The library refuses any other form.
    /// </summary>
    private static bool IsFolderPath(string name)
    {
        return name.Length > 1 && name[0] == '/' && name[^1] == '/' && !name.Contains("//", StringComparison.Ordinal);
    }

    private Result ReadProject(string folderKey)
    {
        int line = LineOf();
        string? path = reader.GetAttribute(PathAttribute);
        if (string.IsNullOrEmpty(path))
        {
            return Result.Failure(failure.ErrorFor(
                $"has a {ProjectElement} without a {PathAttribute} attribute on line {line}."));
        }

        if (path.Length > limits.MaxPathLength)
        {
            return Result.Failure(failure.ErrorFor(
                $"has a {PathAttribute} attribute longer than {limits.MaxPathLength} characters on line {line}."));
        }

        if (projectPaths.Count >= limits.MaxProjects)
        {
            return Result.Failure(failure.ErrorFor(
                $"lists more than {limits.MaxProjects} projects; the {ProjectElement} element on line {line} is past the limit."));
        }

        ProjectPath key = KeyOf(path);
        if (!listedPaths.Add(key))
        {
            return Result.Failure(failure.ErrorFor(
                $"lists '{path}' more than once; the second listing is on line {line}."));
        }

        string name = key.NameWithoutExtension;
        if (!RecordName(folderKey, name))
        {
            return Result.Failure(failure.ErrorFor(
                $"lists the project name '{name}' more than once in {DescribeFolder(folderKey)}; "
                + $"the second listing is on line {line}."));
        }

        projectPaths.Add(new SolutionEntry(Path: path, Name: null));
        return SkipElement();
    }

    /// <summary>
    /// Records a project name in its solution folder. The library rejects a second project with the same name in one folder,
    /// whatever its extension or letter case, so a folder keeps the names it has already seen.
    /// </summary>
    /// <param name="folderKey">The path of the solution folder, or the empty path for the root.</param>
    /// <param name="name">The file name of the project without its extension.</param>
    /// <returns>False when the folder already holds a project with that name.</returns>
    private bool RecordName(string folderKey, string name)
    {
        if (!namesByFolder.TryGetValue(folderKey, out HashSet<string>? names))
        {
            names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            namesByFolder.Add(folderKey, names);
        }

        return names.Add(name);
    }

    // A folder key has no trailing slash, so the slash is added back to name the folder as the file writes it.
    private static string DescribeFolder(string folderKey)
    {
        return folderKey.Length == 0 ? "the root of the solution" : $"the solution folder '{folderKey}/'";
    }

    /// <summary>
    /// Moves the reader past the element it is on, including its content, and checks that no element of the content is
    /// nested deeper than the limit.
    /// </summary>
    private Result SkipElement()
    {
        if (reader.IsEmptyElement)
        {
            return Result.Success();
        }

        int startDepth = reader.Depth;
        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.EndElement && reader.Depth == startDepth)
            {
                return Result.Success();
            }

            if (reader.NodeType == XmlNodeType.Element && reader.Depth > MaxNestingDepth)
            {
                return Result.Failure(failure.ErrorFor(
                    $"is nested more than {MaxNestingDepth} levels deep on line {LineOf()}."));
            }
        }

        return Truncated();
    }

    private Result Truncated()
    {
        return Result.Failure(failure.ErrorFor("ends before its Solution element is closed."));
    }

    /// <summary>
    /// Gets the identity of a listed project, which the library's duplicate check compares: separators, letter case and
    /// <c>..</c> segments do not make two listings differ. The path is resolved from the solution folder, so it is the
    /// same key that the solution folder rule gives.
    /// </summary>
    private static ProjectPath KeyOf(string path)
    {
        return ProjectPath.From(string.Empty).Combine(path);
    }

    private bool IsNamed(string name)
    {
        return string.Equals(reader.LocalName, name, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the line of the element the reader is on, or 0 when the reader does not keep line information.
    /// </summary>
    private int LineOf()
    {
        return reader is IXmlLineInfo lineInfo && lineInfo.HasLineInfo() ? lineInfo.LineNumber : 0;
    }
}

using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The state of one evaluation pass or walk of a project: its properties, its references, what it could not decide, and the
/// imports it has followed. A project makes a state for each pass and each walk, so projects read in parallel share nothing.
/// </summary>
internal sealed class ProjectState(
    SourceFile project,
    ProjectPath solutionDirectory,
    EvaluationRun run,
    IReadOnlyDictionary<string, string> configuredProperties,
    ProjectScope scope,
    FileOutline body,
    IReadOnlySet<ProjectPath>? solutionProjects,
    bool keepsMarks = false)
{
    private readonly MemoInputs inputs = new();

    /// <summary>
    /// Gets the project file.
    /// </summary>
    public SourceFile Project { get; } = project;

    /// <summary>
    /// Gets the folder of the solution, which the solution-relative form of a matched file is taken from.
    /// </summary>
    public ProjectPath SolutionDirectory { get; } = solutionDirectory;

    /// <summary>
    /// Gets the projects of the solution, relative to its folder, or null when the caller did not give them. A wildcard
    /// match is an edge only when it is in this set.
    /// </summary>
    public IReadOnlySet<ProjectPath>? SolutionProjects { get; } = solutionProjects;

    /// <summary>
    /// Gets the folder of the project, which relative item paths start from.
    /// </summary>
    public ProjectPath ProjectDirectory { get; } = ProjectPath.From(project.Directory);

    /// <summary>
    /// Gets the run that the project belongs to.
    /// </summary>
    public EvaluationRun Run { get; } = run;

    /// <summary>
    /// Gets what the evaluation may read: the relevant names and the files they account for.
    /// </summary>
    public ProjectScope Scope { get; } = scope;

    /// <summary>
    /// Gets the outline of a file of the evaluation: the project body or an imported file.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>The outline, or null when the imported file cannot be read.</returns>
    public FileOutline? OutlineOf(SourceFile file)
    {
        if (ReferenceEquals(file, Project))
        {
            return body;
        }

        return Run.Outline(file.FullPath).TryGetValue(out FileOutline? outline) ? outline : null;
    }

    /// <summary>
    /// Gets the expander for value texts. It holds the properties of the project and what the evaluation could not decide.
    /// </summary>
    public TemplateExpander Expander { get; } = CreateExpander(project, run, solutionDirectory, configuredProperties, keepsMarks);

    /// <summary>
    /// Gets the properties of the project as the passes see them.
    /// </summary>
    public PropertyEnvironment Properties => Expander.Properties;

    /// <summary>
    /// Gets what the evaluation could not decide.
    /// </summary>
    public EvaluationDiagnostics Diagnostics => Expander.Diagnostics;

    /// <summary>
    /// Gets the package folder of the msbuildSdks option, or null when the option does not read SDKs.
    /// </summary>
    /// <returns>The folder as the configuration resolves it.</returns>
    public string? SdkPackageFolder()
    {
        return configuredProperties.TryGetValue(SlnfGenConfig.MSBuildSdksFolderProperty, out string? folder) ? folder : null;
    }

    /// <summary>
    /// Gets the Sdk.props or Sdk.targets of the package folder that an SDK import reads, and reports a pinned SDK that is not read.
    /// </summary>
    /// <param name="import">The import, of kind CommonProps or CommonTargets.</param>
    /// <returns>The full path of the file, or null when the import reads no file of the package folder.</returns>
    public string? SdkFileOf(ImportStatement import)
    {
        return SdkImportFile.Of(import, this);
    }

    /// <summary>
    /// Gets the references of the project.
    /// </summary>
    public ReferenceList References { get; } = new();

    /// <summary>
    /// Gets the item statements that the item pass evaluates after every property of the project is known.
    /// </summary>
    public List<DeferredItem> DeferredItems { get; } = [];

    /// <summary>
    /// Gets the files on the import chain that is being evaluated, the project file first.
    /// </summary>
    public List<string> ImportChain { get; } = [];

    /// <summary>
    /// Gets what is left of the entries that the wildcards of this evaluation may read.
    /// </summary>
    public WalkAllowance Walks { get; } = new(run.Wildcards.Budget);

    /// <summary>
    /// Expands a wildcard, charged to the walk budget of this evaluation.
    /// </summary>
    /// <param name="fullPattern">The pattern as a full path.</param>
    /// <param name="fullExcludes">The exclude patterns as full paths.</param>
    /// <returns>The matches.</returns>
    public WildcardMatches ExpandWildcard(string fullPattern, IReadOnlyList<string> fullExcludes)
    {
        return Run.Wildcards.Get(fullPattern, fullExcludes, Walks);
    }

    /// <summary>
    /// Gets the files that a wildcard import reads, in import order, with the findings of its limits.
    /// </summary>
    /// <param name="file">The file that holds the import.</param>
    /// <param name="pattern">The import path, with * or ?.</param>
    /// <param name="line">The line of the import.</param>
    /// <returns>The files to read; empty when nothing matches or a limit stops the expansion.</returns>
    public IReadOnlyList<string> WildcardFilesOf(SourceFile file, string pattern, int line)
    {
        return WildcardImport.FilesOf(this, file, pattern, line);
    }

    /// <summary>
    /// Gets or sets the number of imports that have been followed in this project.
    /// </summary>
    public int ImportsFollowed
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets the number of file Import elements that this project has visited in all its files.
    /// </summary>
    public int ImportElementsVisited
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets whether the budget of Import elements has been reported for this project.
    /// </summary>
    public bool ElementBudgetReported
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets whether the import depth limit has been reported for this project.
    /// </summary>
    public bool DepthReported
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets whether the import count limit has been reported for this project.
    /// </summary>
    public bool CountReported
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets whether the Directory.Build.props import has been decided, which happens once per project.
    /// </summary>
    public bool PropsDone
    {
        get;
        set;
    }

    /// <summary>
    /// Gets or sets whether the Directory.Build.targets import has been decided, which happens once per project.
    /// </summary>
    public bool TargetsDone
    {
        get;
        set;
    }

    private static TemplateExpander CreateExpander(
        SourceFile project,
        EvaluationRun run,
        ProjectPath solutionDirectory,
        IReadOnlyDictionary<string, string> configuredProperties,
        bool keepsMarks)
    {
        var environment = new PropertyEnvironment(configuredProperties, keepsMarks);
        var diagnostics = new EvaluationDiagnostics(
            solutionDirectory: solutionDirectory,
            cache: run.Findings,
            leader: null,
            log: run.CollectsEvidence ? new SiteLog(sites: run.Sites, solutionDirectory: solutionDirectory, findings: run.Findings) : null);
        return new TemplateExpander(environment, project, run.Probes, diagnostics);
    }

    /// <summary>
    /// Expands a value text with each undefined part marked, when the evaluation records marked texts and the value depends
    /// on an undefined property.
    /// </summary>
    /// <param name="text">The value text.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The marked text, or null when there is none to record.</returns>
    public string? MarkedTextOf(string text, SourceFile file, int line)
    {
        return MarkedTextIn(Expander, text, file, line);
    }

    /// <summary>
    /// Expands a parsed value with each undefined part marked, when the evaluation records marked texts and the value
    /// depends on an undefined property.
    /// </summary>
    /// <param name="template">The parsed value.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The marked text, or null when there is none to record.</returns>
    public string? MarkedTextOf(Template template, SourceFile file, int line)
    {
        return MarkedTextIn(Expander, template, file, line);
    }

    /// <summary>
    /// Tells whether a file is the project file, as opposed to an imported file.
    /// </summary>
    /// <param name="file">The file to test.</param>
    /// <returns>True for the project file.</returns>
    public bool IsProjectFile(SourceFile file)
    {
        return string.Equals(file.FullPath, Project.FullPath, StringComparison.Ordinal);
    }

    /// <summary>
    /// Gets the environments of the other operating systems, when the evaluation shares its systems, or null.
    /// </summary>
    public SystemViews? Views
    {
        get;
        private set;
    }

    /// <summary>
    /// Makes the evaluation share its operating system with others: a statement whose inputs are the same under each of them
    /// is evaluated once, and the others follow the first system's findings.
    /// </summary>
    /// <param name="systems">The other operating systems.</param>
    /// <param name="properties">The global properties of the evaluation, which the other systems take with their own system.</param>
    public void ShareSystems(IReadOnlyList<string> systems, IReadOnlyDictionary<string, string> properties)
    {
        Views = new SystemViews(this, systems, properties);
        Properties.Views = Views;
    }

    /// <summary>
    /// Evaluates the condition of an element.
    /// </summary>
    /// <param name="condition">The condition text, or null when the element has none.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The verdict. A missing condition is true.</returns>
    public Verdict ConditionOf(string? condition, SourceFile file, string existsDirectory, int line)
    {
        return ConditionOf(Run.Expressions.Parsed(condition), file, existsDirectory, line);
    }

    /// <summary>
    /// Evaluates the parsed condition of an element.
    /// </summary>
    /// <param name="parsed">The parsed condition, or null when the element has none.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The verdict. A missing condition is true.</returns>
    public Verdict ConditionOf(ParsedCondition? parsed, SourceFile file, string existsDirectory, int line)
    {
        if (parsed is null)
        {
            return Verdict.True;
        }

        if (Views is { IsActive: true } views && views.Reads(parsed.Reads))
        {
            return views.Condition(parsed.Node, file, existsDirectory, line);
        }

        return ConditionIn(Expander, parsed.Node, file, existsDirectory, line, forView: false);
    }

    /// <summary>
    /// Evaluates a parsed condition with the expander of one operating system.
    /// </summary>
    /// <param name="expander">The expander of the system.</param>
    /// <param name="condition">The parsed condition.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <param name="forView">True for an operating system other than the first, in an evaluation that the systems share.</param>
    /// <returns>The verdict.</returns>
    public Verdict ConditionIn(
        TemplateExpander expander,
        ConditionNode condition,
        SourceFile file,
        string existsDirectory,
        int line,
        bool forView)
    {
        var conditionScope = new ConditionScope(expander, file, existsDirectory, line);
        if (!ReferenceEquals(file, Project))
        {
            return Run.Memo.Condition(condition, conditionScope, inputs, forView);
        }

        if (forView)
        {
            Run.CountSystemViewEvaluation();
        }

        return condition.Evaluate(conditionScope);
    }

    /// <summary>
    /// Expands a value text.
    /// </summary>
    /// <param name="text">The value text.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The expanded value, or the unknown value with its reason.</returns>
    public ValueOutcome Expand(string text, SourceFile file, int line)
    {
        return Expand(Run.Expressions.Template(text), file, line);
    }

    /// <summary>
    /// Expands a parsed value.
    /// </summary>
    /// <param name="template">The parsed value.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The expanded value, or the unknown value with its reason.</returns>
    public ValueOutcome Expand(Template template, SourceFile file, int line)
    {
        if (template.LiteralText is null && Views is { IsActive: true } views && views.Reads(template.ReadNames))
        {
            return views.Expand(template, file, line);
        }

        return ExpandIn(Expander, template, file, line, forView: false);
    }

    /// <summary>
    /// Expands a parsed value with the expander of one operating system.
    /// </summary>
    /// <param name="expander">The expander of the system.</param>
    /// <param name="template">The parsed value.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <param name="forView">True for an operating system other than the first, in an evaluation that the systems share.</param>
    /// <returns>The expanded value, or the unknown value with its reason.</returns>
    public ValueOutcome ExpandIn(TemplateExpander expander, Template template, SourceFile file, int line, bool forView)
    {
        if (template.LiteralText is not null)
        {
            return expander.Expand(template, file, line);
        }

        if (!ReferenceEquals(file, Project))
        {
            return Run.Memo.Value(template, expander, file, line, inputs, forView);
        }

        if (forView)
        {
            Run.CountSystemViewEvaluation();
        }

        return expander.Expand(template, file, line);
    }

    /// <summary>
    /// Expands a value text with each undefined part marked, with the expander of one operating system, when the evaluation
    /// records marked texts and the value depends on an undefined property.
    /// </summary>
    /// <param name="expander">The expander of the system.</param>
    /// <param name="text">The value text.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The marked text, or null when there is none to record.</returns>
    public string? MarkedTextIn(TemplateExpander expander, string text, SourceFile file, int line)
    {
        return expander.Properties.KeepsMarks ? MarkedTextIn(expander, Run.Expressions.Template(text), file, line) : null;
    }

    /// <summary>
    /// Expands a parsed value with each undefined part marked, with the expander of one operating system, when the
    /// evaluation records marked texts and the value depends on an undefined property.
    /// </summary>
    /// <param name="expander">The expander of the system.</param>
    /// <param name="template">The parsed value.</param>
    /// <param name="file">The file that holds the text.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The marked text, or null when there is none to record.</returns>
    public static string? MarkedTextIn(TemplateExpander expander, Template template, SourceFile file, int line)
    {
        if (!expander.Properties.KeepsMarks)
        {
            return null;
        }

        return expander.ReadsUndefined(template, file) ? expander.MarkedText(template, file, line) : null;
    }
}

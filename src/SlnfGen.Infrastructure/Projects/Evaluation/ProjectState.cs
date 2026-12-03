using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The state of the evaluation of one project: its properties, its references, what it could not decide, and the imports it
/// has followed. One state is made for each project, so projects read in parallel share nothing.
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
        return new TemplateExpander(environment, project, run.Probes, new EvaluationDiagnostics(solutionDirectory, run.Findings));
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
        if (!Properties.KeepsMarks)
        {
            return null;
        }

        Template template = Run.Expressions.Template(text);
        return Expander.ReadsUndefined(template, file) ? Expander.MarkedText(template, file, line) : null;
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
    /// Evaluates the condition of an element.
    /// </summary>
    /// <param name="condition">The condition text, or null when the element has none.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The verdict. A missing condition is true.</returns>
    public Verdict ConditionOf(string? condition, SourceFile file, string existsDirectory, int line)
    {
        ConditionNode? parsed = Run.Expressions.Condition(condition);
        if (parsed is null)
        {
            return Verdict.True;
        }

        var conditionScope = new ConditionScope(Expander, file, existsDirectory, line);
        return ReferenceEquals(file, Project)
            ? parsed.Evaluate(conditionScope)
            : Run.Memo.Condition(parsed, conditionScope, inputs);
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
        Template template = Run.Expressions.Template(text);
        if (template.LiteralText is not null || ReferenceEquals(file, Project))
        {
            return Expander.Expand(template, file, line);
        }

        return Run.Memo.Value(template, Expander, file, line, inputs);
    }
}

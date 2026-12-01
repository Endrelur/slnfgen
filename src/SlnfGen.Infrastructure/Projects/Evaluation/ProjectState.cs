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
    IReadOnlyDictionary<string, string> configuredProperties)
{
    /// <summary>
    /// Gets the project file.
    /// </summary>
    public SourceFile Project { get; } = project;

    /// <summary>
    /// Gets the folder of the project, which relative item paths start from.
    /// </summary>
    public ProjectPath ProjectDirectory { get; } = ProjectPath.From(project.Directory);

    /// <summary>
    /// Gets the run that the project belongs to.
    /// </summary>
    public EvaluationRun Run { get; } = run;

    /// <summary>
    /// Gets the expander for value texts. It holds the properties of the project and what the evaluation could not decide.
    /// </summary>
    public TemplateExpander Expander { get; } = CreateExpander(project, run, solutionDirectory, configuredProperties);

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
        IReadOnlyDictionary<string, string> configuredProperties)
    {
        var environment = new PropertyEnvironment(configuredProperties);
        return new TemplateExpander(environment, project, run.Probes, new EvaluationDiagnostics(solutionDirectory));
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
    /// <param name="condition">The parsed condition, or null when the element has none.</param>
    /// <param name="file">The file that holds the element.</param>
    /// <param name="existsDirectory">The folder that a relative Exists path starts from.</param>
    /// <param name="line">The line of the element.</param>
    /// <returns>The verdict. A missing condition is true.</returns>
    public Verdict ConditionOf(ConditionNode? condition, SourceFile file, string existsDirectory, int line)
    {
        return condition is null
            ? Verdict.True
            : condition.Evaluate(new ConditionScope(Expander, file, existsDirectory, line));
    }
}

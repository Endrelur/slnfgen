using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates one project: the slice of its own statements and of the imports they lead to, then its item groups, and turns the
/// result into the references that the graph uses. The slice holds only what can change a ProjectReference, so nothing else is
/// evaluated or reported. A project whose slice reads the target framework and that lists several frameworks is evaluated
/// once without a framework and once per framework, as MSBuild does, and its references are the union.
/// </summary>
/// <param name="run">The run that shares the parsed files and the answers about the disk.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
/// <param name="configuredProperties">The properties that the configuration sets, which win over every file.</param>
/// <param name="solutionProjects">The projects of the solution, relative to its folder, or null when not given.</param>
internal sealed class ProjectEvaluator(
    EvaluationRun run,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configuredProperties,
    IReadOnlySet<ProjectPath>? solutionProjects)
{
    // A hostile or generated list could ask for any number of evaluations; the largest need measured on the corpus is 27.
    private const int MaxEvaluations = 64;
    private static readonly string LimitMessage =
        "the project needs {0} evaluations for its dimensions ({1}); the first "
        + MaxEvaluations.ToString(CultureInfo.InvariantCulture)
        + " are evaluated and the rest are not";

    /// <summary>
    /// Evaluates a parsed project.
    /// </summary>
    /// <param name="document">The project file, parsed.</param>
    /// <param name="fullPath">The full path of the project file.</param>
    /// <param name="project">The project, relative to the solution.</param>
    /// <returns>The references of the project, resolved and unresolved.</returns>
    public ProjectReferences Evaluate(ProjectDocument document, ProjectPath fullPath, ProjectPath project)
    {
        var source = SourceFile.Of(fullPath);
        var body = FileOutline.Of(document.Body, source, run);
        GlobalNames globals = run.ChainKeys.NamesOf(configuredProperties);
        ChainRelevance chain = run.Chains.For(run.ChainKeys.For(body, source, run, globals), run);
        EvaluationPasses passes = new(run, solutionDirectory, solutionProjects, document, source, body, chain, globals);
        ProjectState outer = passes.Evaluate(passes.FirstScope(), configuredProperties, ReadsFramework, out ProjectScope scope);
        if (!ReadsFramework(scope) || !FrameworkDimension.IsCrossTargeting(outer.Properties))
        {
            return Collect(outer, project);
        }

        return EvaluateFrameworks(passes, outer, scope, source, project);
    }

    private bool ReadsFramework(ProjectScope scope)
    {
        return FrameworkDimension.IsRead(scope.Names, configuredProperties);
    }

    /// <summary>
    /// Evaluates a multi-target project once per framework after its outer evaluation, within the limit of evaluations, and
    /// unions the references.
    /// </summary>
    private ProjectReferences EvaluateFrameworks(
        EvaluationPasses passes,
        ProjectState outer,
        ProjectScope outerScope,
        SourceFile source,
        ProjectPath project)
    {
        ReferenceUnion union = new(run, solutionDirectory);
        union.Add(outer, isOuter: true);
        IReadOnlyList<string> frameworks = FrameworkDimension.EntriesOf(outer.Properties);
        ProjectScope scope = outerScope;
        int evaluations = 1;
        foreach (string framework in frameworks)
        {
            if (evaluations == MaxEvaluations)
            {
                union.Add(LimitFinding(source, needed: 1 + frameworks.Count));
                break;
            }

            evaluations++;
            run.Dimensions.Count(EvaluationDimension.TargetFramework);
            ProjectState inner = passes.Evaluate(scope.Again(), WithFramework(framework), static _ => false, out scope);
            union.Add(inner, isOuter: false);
        }

        return union.Build(project);
    }

    private Dictionary<string, string> WithFramework(string framework)
    {
        return new Dictionary<string, string>(configuredProperties, StringComparer.OrdinalIgnoreCase)
        {
            [FrameworkDimension.FrameworkProperty] = framework,
        };
    }

    private UnresolvedReference LimitFinding(SourceFile source, int needed)
    {
        return run.Findings.Note(
            solutionDirectory,
            UnresolvedReferenceKind.DimensionLimit,
            source.FullPath,
            line: 0,
            LimitMessage,
            needed.ToString(CultureInfo.InvariantCulture),
            FrameworkDimension.FrameworkProperty);
    }

    private ProjectReferences Collect(ProjectState state, ProjectPath project)
    {
        ReferenceCollector collector = new();
        foreach (ProjectPath target in state.References.Targets)
        {
            collector.AddResolved(run.RelativePaths.Of(solutionDirectory, target));
        }

        foreach (UnresolvedReference finding in state.Diagnostics.Findings)
        {
            collector.AddUnresolved(finding);
        }

        return collector.Build(project);
    }
}

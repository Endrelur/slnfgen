using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates one project: the slice of its own statements and of the imports they lead to, then its item groups, and turns the
/// result into the references that the graph uses. The slice holds only what can change a ProjectReference, so nothing else is
/// evaluated or reported. A project whose slice reads a dimension (the configuration, the platform or the target framework) is
/// evaluated for each combination of its values, as a solution build does, and its references are the union.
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
        IReadOnlyList<string> systems = DimensionValues.SystemsOf(configuredProperties);
        IReadOnlyList<string> otherSystems = run.SharesSystems && systems.Count > 1 ? [.. systems.Skip(1)] : [];
        ProjectState first = passes.Evaluate(
            passes.FirstScope(),
            DimensionValues.FirstEvaluation(configuredProperties, systems[0]),
            scope => DimensionUse.KeepsMarks(scope, configuredProperties),
            otherSystems,
            out ProjectScope scope);
        var use = DimensionUse.Of(scope.Names, configuredProperties);
        if (IsComplete(use, first, otherSystems.Count))
        {
            return Collect(first, project);
        }

        return new EvaluationWalk(run, passes, solutionDirectory, configuredProperties, use, source, scope, systems).Run(first, project);
    }

    /// <summary>
    /// Tells whether the first evaluation gives the project's references on its own: no dimension is enumerated, or only the
    /// operating systems, and the other systems took the first evaluation as it is, so they add no edge, finding or GEN010.
    /// </summary>
    private bool IsComplete(DimensionUse use, ProjectState first, int otherSystems)
    {
        if (!use.Any)
        {
            return true;
        }

        if (use.Configuration || use.Platform || FrameworkDimension.IsCrossTargeting(first.Properties))
        {
            return false;
        }

        if (!use.OperatingSystem)
        {
            return true;
        }

        if (first.Views is not { SharesEverything: true })
        {
            return false;
        }

        run.Dimensions.Count(EvaluationDimension.SharedOperatingSystem, otherSystems);
        return true;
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

        state.Diagnostics.Log?.AddTo(collector: collector, isOuter: false);
        return collector.Build(project);
    }
}

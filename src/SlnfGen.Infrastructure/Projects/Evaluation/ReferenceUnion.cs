using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The references of a project that is evaluated more than once: the union of the edges of every evaluation, and each finding
/// once. A finding that one evaluation reports twice is kept twice, as a single evaluation would keep it.
/// </summary>
/// <param name="run">The run, which gives the solution-relative form of each referenced project.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
internal sealed class ReferenceUnion(EvaluationRun run, ProjectPath solutionDirectory)
{
    private readonly ReferenceCollector collector = new();
    private readonly Dictionary<UnresolvedReference, int> kept = [];
    private readonly List<SiteLog> mergedLogs = [];

    /// <summary>
    /// Adds the references and the findings of one evaluation.
    /// </summary>
    /// <param name="state">The state at the end of the evaluation.</param>
    /// <param name="findings">The findings of the evaluation: the state's own, or those of another operating system that shares
    /// the state.</param>
    /// <param name="isOuter">True for the outer evaluation of a multi-target project, which does not report TargetFramework as
    /// undefined.</param>
    public void Add(ProjectState state, IReadOnlyList<UnresolvedReference> findings, bool isOuter)
    {
        foreach (ProjectPath target in state.References.Targets)
        {
            collector.AddResolved(run.RelativePaths.Of(solutionDirectory, target));
        }

        Dictionary<UnresolvedReference, int> counted = [];
        foreach (UnresolvedReference finding in findings)
        {
            if (!isOuter || !FrameworkDimension.IsUndefinedFramework(finding))
            {
                int count = counted.GetValueOrDefault(finding) + 1;
                counted[finding] = count;
                if (count > kept.GetValueOrDefault(finding))
                {
                    kept[finding] = count;
                    collector.AddUnresolved(finding);
                }
            }
        }

        AddLog(state.Diagnostics.Log, isOuter);
    }

    /// <summary>
    /// Adds the facts that an evaluation logged for the evidence, once per evaluation: an evaluation that other systems share is
    /// added once for each of them, and its log holds the reads of all of them. The outer evaluation of a multi-target project
    /// reads TargetFramework undefined without a finding, so those reads are left out, as the finding is.
    /// </summary>
    /// <param name="log">The log of the evaluation, or null when the run does not collect evidence.</param>
    /// <param name="isOuter">True for the outer evaluation of a multi-target project.</param>
    public void AddLog(SiteLog? log, bool isOuter)
    {
        if (log is null || mergedLogs.Exists(merged => ReferenceEquals(merged, log)))
        {
            return;
        }

        mergedLogs.Add(log);
        log.AddTo(collector: collector, isOuter: isOuter);
    }

    /// <summary>
    /// Adds a fact about the project that an evaluation of an operating system meets.
    /// </summary>
    /// <param name="fact">The fact.</param>
    public void AddFact(ReferenceFact fact)
    {
        if (run.CollectsEvidence)
        {
            collector.AddFact(fact);
        }
    }

    /// <summary>
    /// Adds a finding about the project as a whole, such as the evaluation limit.
    /// </summary>
    /// <param name="finding">The finding.</param>
    public void Add(UnresolvedReference finding)
    {
        collector.AddUnresolved(finding);
    }

    /// <summary>
    /// Makes the references of the project.
    /// </summary>
    /// <param name="project">The project, relative to the solution.</param>
    /// <returns>The references.</returns>
    public ProjectReferences Build(ProjectPath project)
    {
        return collector.Build(project);
    }
}

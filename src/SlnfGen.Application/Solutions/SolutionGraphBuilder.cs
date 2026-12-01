using SlnfGen.Application.Findings;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Builds the dependency graph of every solution in a run, reading the project files of each solution in turn.
/// </summary>
internal sealed class SolutionGraphBuilder(ProjectReadRunner readRunner)
{
    private const string SummaryHint = "Fix the findings listed above and run again to see the rest.";

    /// <summary>
    /// Builds one graph per solution and collects the findings made while reading.
    /// </summary>
    /// <param name="solutionPaths">The distinct solution paths, in the order the graphs are reported.</param>
    /// <param name="models">The solution models keyed by path.</param>
    /// <param name="properties">The property values used to resolve project references.</param>
    /// <param name="parallelism">The number of workers that read project files.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>The graphs and findings, or the failure that stopped the reading.</returns>
    public Result<SolutionGraphSet> BuildAll(
        IReadOnlyList<ProjectPath> solutionPaths,
        IReadOnlyDictionary<ProjectPath, SolutionModel> models,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        CancellationToken cancellationToken)
    {
        Dictionary<ProjectPath, ProjectGraph> graphs = [];
        List<Finding> findings = [];
        foreach (ProjectPath solutionPath in solutionPaths)
        {
            List<Finding> solutionFindings = [];
            Result<ProjectGraph> graph =
                Build(models[solutionPath], properties, parallelism, solutionFindings, cancellationToken);
            findings.AddRange(FindingCap.Limit(
                findings: solutionFindings,
                limit: FindingCap.GraphLimit,
                scope: $"solution '{solutionPath.Value}'",
                summaryHint: SummaryHint));
            if (!graph.TryGetValue(out ProjectGraph? projectGraph))
            {
                graph.TryGetError(out Error graphError);
                return Result.Failure<SolutionGraphSet>(graphError);
            }

            graphs.Add(solutionPath, projectGraph);
        }

        return Result.Success(new SolutionGraphSet(GraphsBySolution: graphs, Findings: findings));
    }

    private Result<ProjectGraph> Build(
        SolutionModel solution,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        List<Finding> findings,
        CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<Result<ProjectReferences>>> reads =
            readRunner.ReadAll(solution, properties, parallelism, cancellationToken);
        return reads.Bind(readResults => new SolutionGraphAssembler(solution.Projects, readResults, findings).Build());
    }
}

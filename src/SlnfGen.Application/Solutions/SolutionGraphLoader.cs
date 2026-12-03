using SlnfGen.Application.Findings;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Loads the solutions that a run needs and builds their dependency graphs. Each solution is read once, its project files
/// are read, and one graph is assembled per solution. Generate loads every solution of its filters with <see cref="Load"/>;
/// doctor reads and builds one solution at a time with a silent progress reporter. The evidence of the findings is collected only
/// when the run asks for it.
/// </summary>
internal sealed class SolutionGraphLoader(
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReader,
    IProgressReporter progressReporter,
    bool collectEvidence)
{
    private const string ReadingProjectsPhase = "Reading projects";
    private const string SummaryHint = "Fix the findings listed above and run again to see the rest.";

    private readonly ProjectReadRunner readRunner = new(projectReader, progressReporter);

    /// <summary>
    /// Loads the graph of every solution that the filters of a configuration use. The project reading is reported as one
    /// progress phase.
    /// </summary>
    /// <param name="paths">Resolves the full path of each solution and the property values.</param>
    /// <param name="parallelism">The number of workers that read project files. One or less means one thread.</param>
    /// <param name="cancellationToken">Stops the loading between projects when cancelled.</param>
    /// <returns>The graphs and the findings, or the failure of the first solution that cannot be read or built.</returns>
    public Result<SolutionGraphSet> Load(ConfigPathResolver paths, int parallelism, CancellationToken cancellationToken)
    {
        List<ProjectPath> solutionPaths = paths.DistinctSolutionPaths();
        Result<IReadOnlyDictionary<ProjectPath, SolutionModel>> models = ReadModels(solutionPaths);
        return models.Bind(readModels =>
            BuildWithProgress(solutionPaths, readModels, paths.ResolvedProperties, parallelism, cancellationToken));
    }

    /// <summary>
    /// Reads one solution and drops repeated project entries, so that a project is identified by its path alone.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <returns>The solution model, or the failure of reading the solution.</returns>
    public Result<SolutionModel> ReadModel(ProjectPath solutionPath)
    {
        Result<SolutionModel> read = solutionReader.Read(solutionPath.Value);
        return read.Map(WithDistinctProjects);
    }

    /// <summary>
    /// Builds one graph per solution and collects the findings made while reading. The findings of each solution are
    /// capped separately, and a solution whose graph cannot be built fails the whole build.
    /// </summary>
    /// <param name="solutionPaths">The distinct solution paths, in the order the graphs are reported.</param>
    /// <param name="models">The solution models keyed by path.</param>
    /// <param name="properties">The property values used to resolve project references.</param>
    /// <param name="parallelism">The number of workers that read project files.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>The graphs and findings, or the failure that stopped the build.</returns>
    public Result<SolutionGraphSet> BuildGraphs(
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
                BuildGraph(models[solutionPath], properties, parallelism, solutionFindings, cancellationToken);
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

    private Result<IReadOnlyDictionary<ProjectPath, SolutionModel>> ReadModels(IReadOnlyList<ProjectPath> solutionPaths)
    {
        Dictionary<ProjectPath, SolutionModel> models = [];
        foreach (ProjectPath solutionPath in solutionPaths)
        {
            Result<SolutionModel> read = ReadModel(solutionPath);
            if (!read.TryGetValue(out SolutionModel? model))
            {
                read.TryGetError(out Error readError);
                return Result.Failure<IReadOnlyDictionary<ProjectPath, SolutionModel>>(readError);
            }

            models.Add(solutionPath, model);
        }

        return Result.Success<IReadOnlyDictionary<ProjectPath, SolutionModel>>(models);
    }

    private Result<SolutionGraphSet> BuildWithProgress(
        IReadOnlyList<ProjectPath> solutionPaths,
        IReadOnlyDictionary<ProjectPath, SolutionModel> models,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        CancellationToken cancellationToken)
    {
        int totalProjects = models.Values.Sum(model => model.Projects.Count);
        progressReporter.Start(ReadingProjectsPhase, totalProjects);

        Result<SolutionGraphSet> built =
            BuildGraphs(solutionPaths, models, properties, parallelism, cancellationToken);
        if (built.IsSuccess)
        {
            progressReporter.Complete();
        }

        return built;
    }

    private Result<ProjectGraph> BuildGraph(
        SolutionModel solution,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        List<Finding> findings,
        CancellationToken cancellationToken)
    {
        string solutionFile = Path.GetFileName(solution.FullPath);
        findings.AddRange(solution.WebSites.Select(site => SolutionFindings.WebSiteEntry(site, solutionFile)));
        Result<IReadOnlyList<Result<ProjectReferences>>> reads =
            readRunner.ReadAll(solution, properties, parallelism, cancellationToken);
        return reads.Bind(readResults => new SolutionGraphAssembler(solution.Projects, readResults, findings, collectEvidence).Build());
    }

    private static SolutionModel WithDistinctProjects(SolutionModel model)
    {
        return model with
        {
            Projects = model.Projects.Distinct().ToList(),
        };
    }
}

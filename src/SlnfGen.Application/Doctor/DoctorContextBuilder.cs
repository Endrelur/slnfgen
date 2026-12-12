using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Loads the configuration, the solutions and the filter files that the doctor checks read, so that every check sees one
/// snapshot.
/// </summary>
internal sealed class DoctorContextBuilder(
    IConfigLoader configLoader,
    ISolutionReader solutionReader,
    IProjectReferenceReaderFactory projectReaderFactory,
    ISelectionResolver selectionResolver,
    IFilterStore filterStore)
{
    private const int SingleWorker = 1;

    private static readonly IProgressReporter SilentProgress = new SilentProgressReporter();

    /// <summary>
    /// Loads the configuration, then each solution that its filters use, once per solution.
    /// </summary>
    /// <param name="configPath">The full path of the configuration file.</param>
    /// <param name="collectEvidence">True to collect the facts that the evidence of a finding names, for a JSON report.</param>
    /// <param name="cancellationToken">Stops the loading between solutions when cancelled.</param>
    /// <returns>The context. It has no solutions when the configuration cannot be loaded.</returns>
    public DoctorContext Build(string configPath, bool collectEvidence, CancellationToken cancellationToken)
    {
        Result<SlnfGenConfig> config = configLoader.Load(configPath);
        if (!config.TryGetValue(out SlnfGenConfig? loadedConfig))
        {
            return new DoctorContext(ConfigPath: configPath, Config: config, Solutions: []);
        }

        ConfigPathResolver paths = new(loadedConfig);
        var graphLoader = new SolutionGraphLoader(
            solutionReader,
            projectReaderFactory.Create(followImports: loadedConfig.FollowImports, collectEvidence: collectEvidence),
            SilentProgress,
            collectEvidence: collectEvidence);
        List<DoctorSolution> solutions = [];
        foreach (ProjectPath solutionPath in paths.DistinctSolutionPaths())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            solutions.Add(LoadSolution(graphLoader, loadedConfig, paths, solutionPath, cancellationToken));
        }

        return new DoctorContext(ConfigPath: configPath, Config: config, Solutions: solutions);
    }

    /// <summary>
    /// Loads a solution, its graph and the configured filters that use it. A solution that could not be read or built has
    /// no graph, and the reason is in its findings.
    /// </summary>
    /// <param name="graphLoader">The loader of this run, which shares its project reader across the solutions.</param>
    /// <param name="config">The configuration whose filters name the solution.</param>
    /// <param name="paths">Resolves the solution and filter file paths.</param>
    /// <param name="solutionPath">The full path of the solution to load.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>The loaded solution.</returns>
    private DoctorSolution LoadSolution(
        SolutionGraphLoader graphLoader,
        SlnfGenConfig config,
        ConfigPathResolver paths,
        ProjectPath solutionPath,
        CancellationToken cancellationToken)
    {
        Result<SolutionModel> model = graphLoader.ReadModel(solutionPath);
        Result<SolutionGraphSet> graphs = model.Bind(readModel => graphLoader.BuildGraphs(
            solutionPaths: [solutionPath],
            models: new Dictionary<ProjectPath, SolutionModel> { [solutionPath] = readModel },
            properties: paths.ResolvedProperties,
            parallelism: SingleWorker,
            cancellationToken: cancellationToken));
        ProjectGraph? graph = GraphOf(solutionPath, graphs);
        return new DoctorSolution(
            SolutionPath: solutionPath.Value,
            Model: model,
            Graph: graph,
            LoadFindings: LoadFindingsOf(solutionPath, model, graphs),
            Filters: LoadFilters(config, paths, solutionPath, graph));
    }

    private static ProjectGraph? GraphOf(ProjectPath solutionPath, Result<SolutionGraphSet> graphs)
    {
        return graphs.Match<ProjectGraph?>(
            onSuccess: built => built.GraphsBySolution[solutionPath],
            onFailure: error => null);
    }

    private static IReadOnlyList<Finding> LoadFindingsOf(
        ProjectPath solutionPath,
        Result<SolutionModel> model,
        Result<SolutionGraphSet> graphs)
    {
        if (model.IsFailure)
        {
            return [];
        }

        return graphs.Match<IReadOnlyList<Finding>>(
            onSuccess: built => built.Findings,
            onFailure: error => [GraphNotBuilt(solutionPath, error)]);
    }

    private static Finding GraphNotBuilt(ProjectPath solutionPath, Error error)
    {
        return new Finding(
            Id: GraphCheck.FindingId,
            Severity: Severity.Error,
            Message: $"The dependency graph of '{solutionPath}' could not be built: {error.Message}",
            Hint: "The solution's projects cannot be combined into one graph. Check the solution file.");
    }

    private List<DoctorFilter> LoadFilters(
        SlnfGenConfig config,
        ConfigPathResolver paths,
        ProjectPath solutionPath,
        ProjectGraph? graph)
    {
        List<DoctorFilter> filters = [];
        foreach (FilterSpec filter in config.Filters)
        {
            if (paths.SolutionPathOf(filter).Equals(solutionPath))
            {
                filters.Add(LoadFilter(filter, paths, graph));
            }
        }

        return filters;
    }

    private DoctorFilter LoadFilter(FilterSpec filter, ConfigPathResolver paths, ProjectGraph? graph)
    {
        ProjectPath outputPath = paths.OutputPathOf(filter);
        Result<SolutionFilter> existingFilter = filterStore.Read(outputPath.Value);
        return new DoctorFilter(
            Spec: filter,
            OutputPath: outputPath.Value,
            Selection: SelectionFor(filter, graph),
            ExistingFilter: existingFilter);
    }

    private Result<SelectionResult>? SelectionFor(FilterSpec filter, ProjectGraph? graph)
    {
        if (graph is null)
        {
            return null;
        }

        return selectionResolver.Resolve(filter, graph);
    }
}

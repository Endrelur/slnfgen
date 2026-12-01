using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Loads the solutions that a run needs, each one once, and returns their dependency graphs. The project reading is
/// reported as one progress phase.
/// </summary>
internal sealed class SolutionGraphLoader(
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReader,
    IProgressReporter progressReporter)
{
    private const string ReadingProjectsPhase = "Reading projects";

    private readonly SolutionModelReader modelReader = new(solutionReader);
    private readonly SolutionGraphBuilder graphBuilder = new(new ProjectReadRunner(projectReader, progressReporter));

    /// <summary>
    /// Loads the graph of every solution that the filters of a configuration use.
    /// </summary>
    /// <param name="config">The configuration whose filters name the solutions.</param>
    /// <param name="paths">Resolves the full path of each solution.</param>
    /// <param name="parallelism">The number of workers that read project files. One or less means one thread.</param>
    /// <param name="cancellationToken">Stops the loading between projects when cancelled.</param>
    /// <returns>The graphs and the findings, or the failure of the first solution that cannot be read.</returns>
    public Result<SolutionGraphSet> Load(
        SlnfGenConfig config,
        ConfigPathResolver paths,
        int parallelism,
        CancellationToken cancellationToken)
    {
        var distinctPaths = paths.SolutionPathsOf(config.Filters).Distinct().ToList();
        return modelReader.ReadAll(distinctPaths).Bind(models =>
            BuildWithProgress(distinctPaths, models, paths.ResolvedProperties, parallelism, cancellationToken));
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
            graphBuilder.BuildAll(solutionPaths, models, properties, parallelism, cancellationToken);
        if (built.IsSuccess)
        {
            progressReporter.Complete();
        }

        return built;
    }
}

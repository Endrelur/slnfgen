using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Runs the stages of generation in order for a loaded configuration: load the solutions, then produce the filters.
/// </summary>
internal sealed class GenerationPipeline(
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReferenceReader,
    IFilterStore filterStore,
    ISelectionResolver selectionResolver,
    IFilterDiffer filterDiffer,
    IProgressReporter progressReporter)
{
    private readonly SolutionGraphLoader solutionGraphLoader =
        new(solutionReader, projectReferenceReader, progressReporter);
    private readonly FilterRunner filterRunner =
        new(new FilterGenerator(selectionResolver, filterStore, filterDiffer), progressReporter);

    /// <summary>
    /// Generates every filter of a configuration.
    /// </summary>
    /// <param name="config">The loaded configuration.</param>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when cancelled.</param>
    /// <returns>The report, or the failure that stopped the run.</returns>
    public Result<GenerationReport> Run(
        SlnfGenConfig config,
        GenerateRequest request,
        CancellationToken cancellationToken)
    {
        var paths = new ConfigPathResolver(config);
        WriteMode writeMode = request.DryRun || request.CheckOnly ? WriteMode.Preview : WriteMode.Write;
        return solutionGraphLoader
            .Load(config, paths, request.Parallelism, cancellationToken)
            .Bind(graphs => filterRunner.RunAll(config, graphs, paths, writeMode, cancellationToken));
    }
}

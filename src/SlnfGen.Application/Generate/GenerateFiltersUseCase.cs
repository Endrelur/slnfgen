using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Runs one generate request: loads the configuration, loads the solution graphs, produces the filters and reports them.
/// </summary>
internal sealed class GenerateFiltersUseCase(
    IConfigLoader configLoader,
    ISolutionReader solutionReader,
    IProjectReferenceReaderFactory projectReferenceReaderFactory,
    IFilterStore filterStore,
    ISelectionResolver selectionResolver,
    IFilterDiffer filterDiffer,
    IProgressReporter progressReporter) : IGenerateFiltersUseCase
{
    private readonly FilterRunner filterRunner = new(selectionResolver, filterStore, filterDiffer, progressReporter);

    /// <summary>
    /// Generates every filter in the configuration.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run between projects and between filters when cancelled.</param>
    /// <returns>The report, or a failure that stopped the run before the report could be made.</returns>
    public Result<GenerationReport> Execute(GenerateRequest request, CancellationToken cancellationToken)
    {
        return configLoader.Load(request.ConfigPath)
            .Bind(config => Run(config, request, cancellationToken));
    }

    private Result<GenerationReport> Run(SlnfGenConfig config, GenerateRequest request, CancellationToken cancellationToken)
    {
        ConfigPathResolver paths = new(config);
        WriteMode writeMode = request.DryRun || request.CheckOnly ? WriteMode.Preview : WriteMode.Write;
        var graphLoader = new SolutionGraphLoader(
            solutionReader,
            projectReferenceReaderFactory.Create(followImports: config.FollowImports, collectEvidence: request.CollectEvidence),
            progressReporter,
            collectEvidence: request.CollectEvidence);
        return graphLoader.Load(paths, request.Parallelism, cancellationToken)
            .Bind(graphs => filterRunner.RunAll(config, graphs, paths, writeMode, cancellationToken)
                .Map(runs => CreateReport(runs, graphs.Findings)));
    }

    /// <summary>
    /// Assembles the report from the outcome of each filter, so that the drift rule lives in one place.
    /// </summary>
    /// <param name="runs">What each filter produced, in configuration order.</param>
    /// <param name="loadFindings">Findings from loading the solutions, which come before the filter findings.</param>
    /// <returns>The report. It shows drift when any filter differs from the file on disk or has none.</returns>
    private static GenerationReport CreateReport(IReadOnlyList<FilterRun> runs, IReadOnlyList<Finding> loadFindings)
    {
        var outcomes = runs.Select(run => run.Outcome).ToList();
        List<Finding> findings = [.. loadFindings, .. runs.SelectMany(run => run.Findings)];
        bool hasDrift = outcomes.Any(outcome => outcome.Diff.Kind != FilterChangeKind.Unchanged);
        return new GenerationReport(Filters: outcomes, Findings: findings, HasDrift: hasDrift);
    }
}

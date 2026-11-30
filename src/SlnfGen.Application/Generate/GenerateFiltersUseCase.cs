using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Generate;

/// <summary>
/// Runs the generate pipeline for one request: loads the configuration, then hands it to the pipeline.
/// </summary>
internal sealed class GenerateFiltersUseCase(
    IConfigLoader configLoader,
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReferenceReader,
    IFilterStore filterStore,
    ISelectionResolver selectionResolver,
    IFilterDiffer filterDiffer,
    IProgressReporter progressReporter) : IGenerateFiltersUseCase
{
    private readonly GenerationPipeline pipeline = new(
        solutionReader,
        projectReferenceReader,
        filterStore,
        selectionResolver,
        filterDiffer,
        progressReporter);

    /// <summary>
    /// Generates every filter in the configuration.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run between projects and between filters when cancelled.</param>
    /// <returns>The report, or a failure that stopped the run before the report could be made.</returns>
    public Result<GenerationReport> Execute(GenerateRequest request, CancellationToken cancellationToken)
    {
        return configLoader.Load(request.ConfigPath)
            .Bind(config => pipeline.Run(config, request, cancellationToken));
    }
}

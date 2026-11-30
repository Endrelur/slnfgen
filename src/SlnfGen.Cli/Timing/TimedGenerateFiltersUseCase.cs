using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Timing;

/// <summary>
/// Times each generate run and records the duration, leaving the result of the run unchanged.
/// </summary>
internal sealed class TimedGenerateFiltersUseCase(IGenerateFiltersUseCase inner, IRunTimingRecorder recorder)
    : IGenerateFiltersUseCase
{
    /// <summary>
    /// Runs the generate pipeline and records how long it took.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The result of the inner use case.</returns>
    public Result<GenerationReport> Execute(GenerateRequest request, CancellationToken cancellationToken)
    {
        return recorder.Measure(() => inner.Execute(request, cancellationToken));
    }
}

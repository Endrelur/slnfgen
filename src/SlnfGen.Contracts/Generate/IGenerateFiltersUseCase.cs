using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Generate;

/// <summary>
/// Generates the filters a configuration describes and reports what changed.
/// </summary>
public interface IGenerateFiltersUseCase
{
    /// <summary>
    /// Generates every filter in the configuration.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or a failure that stops the run before a report can be made.</returns>
    Result<GenerationReport> Execute(GenerateRequest request, CancellationToken cancellationToken);
}

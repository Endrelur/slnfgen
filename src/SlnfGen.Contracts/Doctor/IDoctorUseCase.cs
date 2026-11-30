using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// Runs the read-only checks that tell the user whether the configuration, solutions and filters are healthy.
/// </summary>
public interface IDoctorUseCase
{
    /// <summary>
    /// Runs every doctor check against the configuration and reports the findings.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or a failure when the run was cancelled before it finished.</returns>
    Result<DoctorReport> Execute(DoctorRequest request, CancellationToken cancellationToken);
}

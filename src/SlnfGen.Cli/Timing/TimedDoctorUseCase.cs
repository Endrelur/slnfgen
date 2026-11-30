using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Timing;

/// <summary>
/// Times each doctor run and records the duration, leaving the result of the run unchanged.
/// </summary>
internal sealed class TimedDoctorUseCase(IDoctorUseCase inner, IRunTimingRecorder recorder) : IDoctorUseCase
{
    /// <summary>
    /// Runs the doctor checks and records how long they took.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The result of the inner use case.</returns>
    public Result<DoctorReport> Execute(DoctorRequest request, CancellationToken cancellationToken)
    {
        return recorder.Measure(() => inner.Execute(request, cancellationToken));
    }
}

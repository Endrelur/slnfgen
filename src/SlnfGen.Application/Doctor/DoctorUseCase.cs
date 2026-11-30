using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Runs the doctor for one request: loads the configuration, its solutions and filters once, then runs every check in
/// order and reports what they found. It never writes a file.
/// </summary>
internal sealed class DoctorUseCase(
    IConfigLoader configLoader,
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReferenceReader,
    ISelectionResolver selectionResolver,
    IFilterStore filterStore,
    IEnumerable<IDoctorCheck> checks) : IDoctorUseCase
{
    private readonly DoctorContextBuilder contextBuilder = new(
        configLoader,
        new DoctorSolutionLoader(solutionReader, projectReferenceReader, selectionResolver, filterStore));

    /// <summary>
    /// Runs every doctor check against the configuration and reports the findings.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or a cancellation failure when the run was cancelled before the checks ran.</returns>
    public Result<DoctorReport> Execute(DoctorRequest request, CancellationToken cancellationToken)
    {
        DoctorContext context = contextBuilder.Build(request.ConfigPath, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<DoctorReport>(CancellationErrors.Cancelled());
        }

        return Result.Success(DoctorReportFactory.Create(checks, context));
    }
}

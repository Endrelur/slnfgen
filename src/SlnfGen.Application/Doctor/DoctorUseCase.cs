using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Runs the doctor for one request: loads the configuration, its solutions and filters once, then runs every check in
/// order and reports what they found. It never writes a file.
/// </summary>
internal sealed class DoctorUseCase(
    IConfigLoader configLoader,
    ISolutionReader solutionReader,
    IProjectReferenceReaderFactory projectReferenceReaderFactory,
    ISelectionResolver selectionResolver,
    IFilterStore filterStore,
    IEnumerable<IDoctorCheck> checks) : IDoctorUseCase
{
    private readonly DoctorContextBuilder contextBuilder = new(
        configLoader,
        solutionReader,
        projectReferenceReaderFactory,
        selectionResolver,
        filterStore);

    /// <summary>
    /// Runs every doctor check against the configuration and reports the findings.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <param name="cancellationToken">Stops the run when the user cancels it.</param>
    /// <returns>The report, or a cancellation failure when the run was cancelled before the checks ran.</returns>
    public Result<DoctorReport> Execute(DoctorRequest request, CancellationToken cancellationToken)
    {
        DoctorContext context = contextBuilder.Build(configPath: request.ConfigPath, collectEvidence: request.CollectEvidence, cancellationToken: cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<DoctorReport>(CancellationErrors.Cancelled());
        }

        return Result.Success(RunChecks(context));
    }

    /// <summary>
    /// Runs the checks in their registered order and gathers their findings into one report.
    /// </summary>
    /// <param name="context">What doctor loaded for the run.</param>
    /// <returns>The report with the findings of every check, in check order.</returns>
    private DoctorReport RunChecks(DoctorContext context)
    {
        List<Finding> findings = [];
        foreach (IDoctorCheck check in checks)
        {
            findings.AddRange(check.Run(context));
        }

        return new DoctorReport(findings);
    }
}

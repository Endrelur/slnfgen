using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Generate;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Composition;

/// <summary>
/// Maps the outcome of a command to its process exit code, so that scripts can tell success, drift, bad input, failed output
/// and internal faults apart. This is the only place that knows the numbers.
/// </summary>
internal static class ExitCodes
{
    /// <summary>
    /// The run succeeded and found nothing to report as an error.
    /// </summary>
    public const int Success = 0;

    /// <summary>
    /// The check found that a filter differs from disk or is missing.
    /// </summary>
    public const int Drift = 1;

    /// <summary>
    /// The configuration is missing, invalid, or the command was given an argument it cannot use.
    /// </summary>
    public const int ConfigError = 2;

    /// <summary>
    /// The doctor found at least one error.
    /// </summary>
    public const int DoctorErrors = 3;

    /// <summary>
    /// A solution, project or filter could not be read, or a generated finding is an error.
    /// </summary>
    public const int InputError = 4;

    /// <summary>
    /// A file could not be written.
    /// </summary>
    public const int OutputError = 5;

    /// <summary>
    /// The update failed: the release could not be read, the download did not match its checksum, or the executable could
    /// not be replaced. The installed executable is unchanged.
    /// </summary>
    public const int UpdateFailed = 6;

    /// <summary>
    /// A check of the update found a different release than the running one. This is the same code as drift.
    /// </summary>
    public const int UpdateAvailable = Drift;

    /// <summary>
    /// The user cancelled the run. This is the code the framework uses for cancellation.
    /// </summary>
    public const int Cancelled = 130;

    /// <summary>
    /// An unexpected internal error stopped the run.
    /// </summary>
    public const int InternalError = 70;

    private static readonly ErrorCode[] ConfigErrorCodes =
    [
        ErrorCode.ConfigNotFound,
        ErrorCode.ConfigInvalid,
        ErrorCode.InvalidArgument,
    ];

    private static readonly ErrorCode[] UpdateFailureCodes =
    [
        ErrorCode.UpdateFeedUnreachable,
        ErrorCode.UpdateAssetMissing,
        ErrorCode.UpdateChecksumMismatch,
        ErrorCode.UpdateNotSelfContained,
        ErrorCode.UpdateNotWritable,
        ErrorCode.UpdateReplaceFailed,
        ErrorCode.UpdateUnsupportedPlatform,
        ErrorCode.UpdateArchiveInvalid,
        ErrorCode.UpdateFeedInvalid,
    ];

    private static readonly ErrorCode[] InputErrorCodes =
    [
        ErrorCode.SolutionNotFound,
        ErrorCode.SolutionUnreadable,
        ErrorCode.ProjectUnreadable,
        ErrorCode.FilterNotFound,
        ErrorCode.FilterUnreadable,
    ];

    /// <summary>
    /// Maps the category of a failure to its exit code. Categories that no group names are internal errors.
    /// </summary>
    /// <param name="code">The category of the failure.</param>
    /// <returns>The exit code.</returns>
    public static int ForError(ErrorCode code)
    {
        if (ConfigErrorCodes.Contains(code))
        {
            return ConfigError;
        }

        if (InputErrorCodes.Contains(code))
        {
            return InputError;
        }

        if (code == ErrorCode.Cancelled)
        {
            return Cancelled;
        }

        if (code == ErrorCode.OutputWriteFailed)
        {
            return OutputError;
        }

        if (UpdateFailureCodes.Contains(code))
        {
            return UpdateFailed;
        }

        return InternalError;
    }

    /// <summary>
    /// Maps the report of a generate run to its exit code. An error finding means the output is incomplete, which takes
    /// precedence over drift, because drift is only meaningful for a complete run.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="checkOnly">True when the run was a check, in which drift must fail the run.</param>
    /// <returns>The exit code.</returns>
    public static int ForGenerateReport(GenerationReport report, bool checkOnly)
    {
        if (report.Findings.Any(finding => finding.Severity == Severity.Error))
        {
            return InputError;
        }

        if (checkOnly && report.HasDrift)
        {
            return Drift;
        }

        return Success;
    }

    /// <summary>
    /// Maps the report of an update run to its exit code. A check that finds a different release than the running one
    /// exits with <see cref="UpdateAvailable"/>, so that scripts can react. Every other run that reaches a report succeeds.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <param name="checkOnly">True when the run was a check, which only reports and changes nothing.</param>
    /// <returns>The exit code.</returns>
    public static int ForUpdateReport(UpdateReport report, bool checkOnly)
    {
        bool differs = report.Outcome is UpdateOutcome.UpdateAvailable or UpdateOutcome.DowngradeAvailable;
        return checkOnly && differs ? UpdateAvailable : Success;
    }

    /// <summary>
    /// Maps the report of a doctor run to its exit code. Warnings do not fail the run.
    /// </summary>
    /// <param name="report">The report of the run.</param>
    /// <returns>The exit code.</returns>
    public static int ForDoctorReport(DoctorReport report)
    {
        return report.HasErrors ? DoctorErrors : Success;
    }
}

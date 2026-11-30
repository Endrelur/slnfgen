using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Names the generate outcomes that the exit code tests use, so that each table row states its scenario in words.
/// </summary>
internal static class GenerationScenarios
{
    /// <summary>
    /// Creates the result that the generate use case returns for a named scenario.
    /// </summary>
    /// <param name="scenario">The scenario name used by the test table.</param>
    /// <returns>The result for the scenario.</returns>
    public static Result<GenerationReport> For(string scenario)
    {
        return scenario switch
        {
            "clean" => Result.Success(Report(hasDrift: false, Array.Empty<Finding>())),
            "drift" => Result.Success(DriftReport(hasErrorFinding: false)),
            "error finding" => Result.Success(Report(hasDrift: false, [ErrorFinding()])),
            "error finding and drift" => Result.Success(DriftReport(hasErrorFinding: true)),
            "config not found" => Failed(ErrorCode.ConfigNotFound),
            "config invalid" => Failed(ErrorCode.ConfigInvalid),
            "solution not found" => Failed(ErrorCode.SolutionNotFound),
            "project unreadable" => Failed(ErrorCode.ProjectUnreadable),
            "output write failed" => Failed(ErrorCode.OutputWriteFailed),
            "unexpected" => Failed(ErrorCode.Unexpected),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown generate scenario."),
        };
    }

    private static GenerationReport DriftReport(bool hasErrorFinding)
    {
        FilterOutcome changed = ReportFixtures.Outcome("backend", FilterChangeKind.Changed, WriteOutcome.Written);
        List<Finding> findings = hasErrorFinding ? [ErrorFinding()] : [];
        return new GenerationReport(Filters: [changed], Findings: findings, HasDrift: true);
    }

    private static GenerationReport Report(bool hasDrift, IReadOnlyList<Finding> findings)
    {
        return new GenerationReport(Filters: [], Findings: findings, HasDrift: hasDrift);
    }

    private static Finding ErrorFinding()
    {
        return ReportFixtures.FindingWithHint("GEN003", Severity.Error, "Project 'A.csproj' could not be read.");
    }

    private static Result<GenerationReport> Failed(ErrorCode code)
    {
        return Result.Failure<GenerationReport>(new Error(Code: code, Message: "The cause of the failure.", Path: null));
    }
}

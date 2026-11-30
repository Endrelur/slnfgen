using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Builds the doctor outcomes that the exit code tests use, each named by the situation it describes.
/// </summary>
internal static class DoctorScenarios
{
    /// <summary>
    /// Creates the result that the doctor use case returns for a named scenario.
    /// </summary>
    /// <param name="scenario">The scenario name used by the test table.</param>
    /// <returns>The result for the scenario.</returns>
    public static Result<DoctorReport> For(string scenario)
    {
        return scenario switch
        {
            "healthy" => Result.Success(new DoctorReport([Info()])),
            "warning only" => Result.Success(new DoctorReport([Warning()])),
            "error finding" => Result.Success(new DoctorReport([Error()])),
            "config not found" => Failed(ErrorCode.ConfigNotFound),
            "solution not found" => Failed(ErrorCode.SolutionNotFound),
            "unexpected" => Failed(ErrorCode.Unexpected),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown doctor scenario."),
        };
    }

    private static Finding Info()
    {
        return new Finding(Id: "ENV001", Severity: Severity.Info, Message: ".NET runtime found.", Hint: null);
    }

    private static Finding Warning()
    {
        return ReportFixtures.FindingWithHint("CFG002", Severity.Warning, "A filter pattern matches nothing.");
    }

    private static Finding Error()
    {
        return ReportFixtures.FindingWithHint("SOL001", Severity.Error, "The solution file is missing.");
    }

    private static Result<DoctorReport> Failed(ErrorCode code)
    {
        return Result.Failure<DoctorReport>(new Error(Code: code, Message: "The cause of the failure.", Path: null));
    }
}

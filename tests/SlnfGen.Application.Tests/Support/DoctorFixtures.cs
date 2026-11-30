using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds loaded doctor values by hand, for the cases that the real loading cannot produce, such as a failed selection.
/// </summary>
internal static class DoctorFixtures
{
    /// <summary>
    /// Creates a solution that holds one filter and has no graph, so that a test can give the filter any selection.
    /// </summary>
    /// <param name="filter">The filter the solution holds.</param>
    /// <returns>The solution.</returns>
    public static DoctorSolution SolutionHolding(DoctorFilter filter)
    {
        var model = new SolutionModel(GenerateScenario.SolutionPath, "/repo/src", []);
        return new DoctorSolution(
            SolutionPath: GenerateScenario.SolutionPath,
            Model: Result.Success(model),
            Graph: null,
            LoadFindings: [],
            Filters: [filter]);
    }

    /// <summary>
    /// Creates the App filter whose selection failed with the given message.
    /// </summary>
    /// <param name="message">The message of the selection failure.</param>
    /// <returns>The filter.</returns>
    public static DoctorFilter FilterWithFailedSelection(string message)
    {
        var error = new Error(ErrorCode.InvalidArgument, message);
        return new DoctorFilter(
            Spec: DoctorTestBench.AppFilter(),
            OutputPath: GenerateScenario.DefaultOutput,
            Selection: Result.Failure<SelectionResult>(error),
            ExistingFilter: Result.Failure<SolutionFilter>(new Error(ErrorCode.FilterNotFound, "None.")));
    }
}

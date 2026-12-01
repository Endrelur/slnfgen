using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the solutions that the solution reader substitute answers with.
/// </summary>
internal sealed class SolutionRegistry
{
    private readonly Dictionary<string, Result<SolutionModel>> solutions = [];

    /// <summary>
    /// Registers a solution so that reading its path succeeds.
    /// </summary>
    /// <param name="solution">The solution to register.</param>
    public void Register(SolutionFixture solution)
    {
        solutions[solution.FullPath] = Result.Success(solution.Model);
    }

    /// <summary>
    /// Makes reading one solution fail.
    /// </summary>
    /// <param name="fullPath">The full path of the solution.</param>
    /// <param name="error">The failure the reader returns.</param>
    public void Fail(string fullPath, Error error)
    {
        solutions[fullPath] = Result.Failure<SolutionModel>(error);
    }

    /// <summary>
    /// Answers a solution read with the registered model, or with a not-found failure.
    /// </summary>
    /// <param name="solutionPath">The full path the use case asked for.</param>
    /// <returns>The registered result.</returns>
    public Result<SolutionModel> Read(string solutionPath)
    {
        if (solutions.TryGetValue(solutionPath, out Result<SolutionModel>? registered))
        {
            return registered;
        }

        var error = new Error(
            Code: ErrorCode.SolutionNotFound,
            Message: $"No test solution is registered at '{solutionPath}'.",
            Path: solutionPath);
        return Result.Failure<SolutionModel>(error);
    }
}

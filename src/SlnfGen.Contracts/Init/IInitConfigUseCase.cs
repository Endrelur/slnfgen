using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Init;

/// <summary>
/// Creates a starter configuration file that points at a solution, so that a new user can run generate at once.
/// </summary>
public interface IInitConfigUseCase
{
    /// <summary>
    /// Creates the starter configuration file.
    /// </summary>
    /// <param name="request">The options of the run.</param>
    /// <returns>The created paths, or a failure when the file exists, the solution is missing or ambiguous, or the
    /// write fails.</returns>
    Result<InitResult> Execute(InitRequest request);
}

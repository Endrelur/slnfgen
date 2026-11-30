using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Solutions;

/// <summary>
/// Reads the project list of a solution file in either supported format.
/// </summary>
public interface ISolutionReader
{
    /// <summary>
    /// Reads the solution at a path.
    /// </summary>
    /// <param name="solutionPath">The path of a <c>.sln</c> or <c>.slnx</c> file.</param>
    /// <returns>The solution model, or a failure when the file is missing or cannot be parsed.</returns>
    Result<SolutionModel> Read(string solutionPath);
}

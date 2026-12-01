using SlnfGen.Contracts.FileSystem;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Init;

/// <summary>
/// Finds the solution that a new configuration points at: the one the user named, or the only one in the working
/// folder.
/// </summary>
internal sealed class InitSolutionLocator(IFileSystemProbe fileSystem)
{
    /// <summary>
    /// Locates the solution for a new configuration.
    /// </summary>
    /// <param name="solutionOption">The solution path the user named, or null to search the working folder.</param>
    /// <param name="workingDirectory">The folder that relative paths and the search start from.</param>
    /// <returns>The full path of the solution, or the failure that explains why none could be chosen.</returns>
    public Result<ProjectPath> Locate(string? solutionOption, ProjectPath workingDirectory)
    {
        if (solutionOption is null)
        {
            return FindSingleSolution(workingDirectory);
        }

        return RequireSolution(workingDirectory.Combine(solutionOption));
    }

    private Result<ProjectPath> RequireSolution(ProjectPath solutionPath)
    {
        if (!fileSystem.FileExists(solutionPath.Value))
        {
            return Result.Failure<ProjectPath>(InitErrors.ExplicitSolutionMissing(solutionPath.Value));
        }

        return Result.Success(solutionPath);
    }

    private Result<ProjectPath> FindSingleSolution(ProjectPath workingDirectory)
    {
        var solutionPaths = fileSystem.FindSolutionFiles(workingDirectory.Value)
            .Select(ProjectPath.From)
            .ToList();
        if (solutionPaths.Count == 0)
        {
            return Result.Failure<ProjectPath>(InitErrors.NoSolutionFound(workingDirectory.Value));
        }

        if (solutionPaths.Count > 1)
        {
            return Result.Failure<ProjectPath>(InitErrors.AmbiguousSolutions(workingDirectory.Value, solutionPaths));
        }

        return Result.Success(solutionPaths[0]);
    }
}

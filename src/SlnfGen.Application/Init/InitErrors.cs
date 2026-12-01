using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Init;

/// <summary>
/// Creates the failures that init returns, each with a message that tells the user how to continue.
/// </summary>
internal static class InitErrors
{
    /// <summary>
    /// Creates the failure returned when the configuration file already exists.
    /// </summary>
    /// <param name="configPath">The full path of the existing configuration file.</param>
    /// <returns>An invalid-argument failure that suggests another file name.</returns>
    public static Error ConfigAlreadyExists(string configPath)
    {
        return new Error(
            Code: ErrorCode.InvalidArgument,
            Message: $"Config file '{configPath}' already exists. Choose another file name for the new config.",
            Path: configPath);
    }

    /// <summary>
    /// Creates the failure returned when the solution named with the solution option does not exist.
    /// </summary>
    /// <param name="solutionPath">The full path of the missing solution file.</param>
    /// <returns>A solution-not-found failure.</returns>
    public static Error ExplicitSolutionMissing(string solutionPath)
    {
        return new Error(
            Code: ErrorCode.SolutionNotFound,
            Message: $"Solution file '{solutionPath}' does not exist. Check the path given with --solution.",
            Path: solutionPath);
    }

    /// <summary>
    /// Creates the failure returned when the working folder holds no solution to point the config at.
    /// </summary>
    /// <param name="workingDirectory">The folder that was searched.</param>
    /// <returns>A solution-not-found failure that suggests the solution option.</returns>
    public static Error NoSolutionFound(string workingDirectory)
    {
        return new Error(
            Code: ErrorCode.SolutionNotFound,
            Message: $"No .sln or .slnx file was found in '{workingDirectory}'. Pass --solution with the path of one.",
            Path: workingDirectory);
    }

    /// <summary>
    /// Creates the failure returned when the working folder holds more than one solution.
    /// </summary>
    /// <param name="workingDirectory">The folder that was searched.</param>
    /// <param name="solutionPaths">The solutions that were found.</param>
    /// <returns>An invalid-argument failure that lists the solutions and suggests the solution option.</returns>
    public static Error AmbiguousSolutions(string workingDirectory, IReadOnlyList<ProjectPath> solutionPaths)
    {
        string names = string.Join(", ", solutionPaths.Select(path => $"'{path}'"));
        return new Error(
            Code: ErrorCode.InvalidArgument,
            Message: $"Found {solutionPaths.Count} solution files in '{workingDirectory}': {names}. "
                + "Pass --solution to choose one.",
            Path: workingDirectory);
    }
}

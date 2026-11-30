using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the project file reads that the project reader substitute answers with, keyed by solution folder and project.
/// </summary>
internal sealed class ProjectRegistry
{
    private readonly Dictionary<(string Directory, ProjectPath Project), Result<ProjectReferences>> reads = [];

    /// <summary>
    /// Gets or sets the longest time a project read may take, so that parallel tests see reads finish out of order.
    /// </summary>
    public int MaxReadDelayMilliseconds
    {
        get; set;
    }

    /// <summary>
    /// Registers the read result of each project of a solution.
    /// </summary>
    /// <param name="solution">The solution whose projects are registered.</param>
    public void Register(SolutionFixture solution)
    {
        foreach (KeyValuePair<ProjectPath, Result<ProjectReferences>> read in solution.ReadsByProject)
        {
            reads[(solution.Directory, read.Key)] = read.Value;
        }
    }

    /// <summary>
    /// Answers a project read with the registered result, after the configured delay.
    /// </summary>
    /// <param name="request">The read the use case asked for.</param>
    /// <returns>The registered result, or a failure when the project is not registered.</returns>
    public Result<ProjectReferences> Read(ProjectReadRequest request)
    {
        ReadDelay.Apply(MaxReadDelayMilliseconds);
        if (reads.TryGetValue((request.SolutionDirectory, request.Project), out Result<ProjectReferences>? read))
        {
            return read;
        }

        var error = new Error(
            Code: ErrorCode.ProjectUnreadable,
            Message: $"No test project is registered at '{request.Project}'.",
            Path: request.Project.Value);
        return Result.Failure<ProjectReferences>(error);
    }
}

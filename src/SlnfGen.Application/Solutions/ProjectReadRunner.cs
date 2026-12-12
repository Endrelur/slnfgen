using SlnfGen.Application.Cancellation;
using SlnfGen.Contracts.Progress;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Reads the project files of one solution, either on one thread or on several, and keeps every result in the slot of
/// its project id so that the order of the results never depends on timing.
/// </summary>
internal sealed class ProjectReadRunner(IProjectReferenceReader projectReader, IProgressReporter progressReporter)
{
    /// <summary>
    /// Reads every project of a solution.
    /// </summary>
    /// <param name="solution">The solution whose projects are read.</param>
    /// <param name="properties">The property values used to resolve references.</param>
    /// <param name="parallelism">The number of workers. One or less reads on the calling thread.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>One read result per project, in project id order, or a cancellation failure.</returns>
    public Result<IReadOnlyList<Result<ProjectReferences>>> ReadAll(
        SolutionModel solution,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        CancellationToken cancellationToken)
    {
        var reads = new Result<ProjectReferences>[solution.Projects.Count];
        IReadOnlySet<ProjectPath> solutionProjects = solution.Projects.ToHashSet();
        if (parallelism > 1)
        {
            ReadInParallel(solution, solutionProjects, properties, parallelism, reads, cancellationToken);
        }
        else
        {
            ReadInSequence(solution, solutionProjects, properties, reads, cancellationToken);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return Result.Failure<IReadOnlyList<Result<ProjectReferences>>>(CancellationErrors.Cancelled());
        }

        return Result.Success<IReadOnlyList<Result<ProjectReferences>>>(reads);
    }

    private void ReadInSequence(
        SolutionModel solution,
        IReadOnlySet<ProjectPath> solutionProjects,
        IReadOnlyDictionary<string, string> properties,
        Result<ProjectReferences>[] reads,
        CancellationToken cancellationToken)
    {
        for (int projectId = 0; projectId < reads.Length; projectId++)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ReadProject(solution, solutionProjects, properties, reads, projectId);
        }
    }

    private void ReadInParallel(
        SolutionModel solution,
        IReadOnlySet<ProjectPath> solutionProjects,
        IReadOnlyDictionary<string, string> properties,
        int parallelism,
        Result<ProjectReferences>[] reads,
        CancellationToken cancellationToken)
    {
        ParallelOptions options = new()
        {
            MaxDegreeOfParallelism = parallelism
        };
        Parallel.For(0, reads.Length, options, projectId =>
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ReadProject(solution, solutionProjects, properties, reads, projectId);
        });
    }

    private void ReadProject(
        SolutionModel solution,
        IReadOnlySet<ProjectPath> solutionProjects,
        IReadOnlyDictionary<string, string> properties,
        Result<ProjectReferences>[] reads,
        int projectId)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.Directory,
            Project: solution.Projects[projectId],
            Properties: properties,
            SolutionProjects: solutionProjects);
        reads[projectId] = projectReader.Read(request);
        progressReporter.Advance();
    }
}

using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Loads one solution's graph for doctor, without progress output or writes.
/// </summary>
internal sealed class DoctorGraphLoader(ISolutionReader solutionReader, IProjectReferenceReader projectReader)
{
    private const int SingleWorker = 1;

    private readonly SolutionGraphLoader graphLoader =
        new(solutionReader, projectReader, new SilentProgressReporter());

    /// <summary>
    /// Reads a solution and builds its graph.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <param name="properties">The property values used to resolve project references.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>The model, the graph when it could be built, and the findings from building it.</returns>
    public SolutionLoadOutcome Load(
        ProjectPath solutionPath,
        IReadOnlyDictionary<string, string> properties,
        CancellationToken cancellationToken)
    {
        Result<SolutionModel> model = graphLoader.ReadModel(solutionPath);
        Result<SolutionGraphSet> graphs = model.Bind(readModel => graphLoader.BuildGraphs(
            solutionPaths: [solutionPath],
            models: new Dictionary<ProjectPath, SolutionModel> { [solutionPath] = readModel },
            properties: properties,
            parallelism: SingleWorker,
            cancellationToken: cancellationToken));

        return SolutionLoadOutcome.Create(solutionPath, model, graphs);
    }
}

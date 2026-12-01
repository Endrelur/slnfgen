using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// A fixture solution read once in setup: its project list, every project's references and the graph they form. Each
/// benchmark starts from this snapshot so that it measures one phase and not the phases before it.
/// </summary>
internal sealed class LoadedSolution
{
    internal LoadedSolution(
        FixtureSolution fixture,
        SolutionModel model,
        IReadOnlyDictionary<string, string> resolvedProperties,
        IReadOnlyList<Result<ProjectReferences>> reads,
        ProjectGraph graph)
    {
        Fixture = fixture;
        Model = model;
        ResolvedProperties = resolvedProperties;
        Reads = reads;
        Graph = graph;
    }

    /// <summary>
    /// Gets the fixture that this snapshot was read from.
    /// </summary>
    public FixtureSolution Fixture
    {
        get;
    }

    /// <summary>
    /// Gets the solution model with the projects in the order the solution lists them.
    /// </summary>
    public SolutionModel Model
    {
        get;
    }

    /// <summary>
    /// Gets the property values with their paths resolved against the solution folder, as a run resolves them.
    /// </summary>
    public IReadOnlyDictionary<string, string> ResolvedProperties
    {
        get;
    }

    /// <summary>
    /// Gets the read result of every project, in project id order.
    /// </summary>
    public IReadOnlyList<Result<ProjectReferences>> Reads
    {
        get;
    }

    /// <summary>
    /// Gets the dependency graph of the solution.
    /// </summary>
    public ProjectGraph Graph
    {
        get;
    }

    private ProjectReadRequest RequestFor(ProjectPath project)
    {
        return new ProjectReadRequest(
            SolutionDirectory: Model.Directory,
            Project: project,
            Properties: ResolvedProperties);
    }

    /// <summary>
    /// Builds one read request per project, in project id order, with the resolved property values.
    /// </summary>
    /// <returns>The requests.</returns>
    public ProjectReadRequest[] RequestsForEveryProject()
    {
        return [.. Model.Projects.Select(RequestFor)];
    }

    /// <summary>
    /// Builds the read request of the project file that is largest on disk, so one file's cost can be measured.
    /// </summary>
    /// <returns>The request.</returns>
    public ProjectReadRequest RequestForLargestProject()
    {
        ProjectPath largest = Model.Projects
            .OrderByDescending(project => new FileInfo(Path.Combine(Model.Directory, project.Value)).Length)
            .First();
        return RequestFor(largest);
    }
}

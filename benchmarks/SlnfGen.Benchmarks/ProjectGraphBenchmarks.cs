using BenchmarkDotNet.Attributes;
using SlnfGen.Application.Solutions;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures building the dependency graph of a solution, the transitive closure that selection asks for, and the
/// cycle search, on the real project references of a fixture.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class ProjectGraphBenchmarks
{
    private LoadedSolution loaded = null!;
    private ProjectGraphBuilder populatedBuilder = null!;
    private int[] largestClosureRoot = [];

    /// <summary>
    /// Gets or sets the fixture whose graph is built: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Reads the solution once, fills a graph builder with the same projects and edges, and finds the project whose
    /// closure is largest.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        loaded = SolutionLoader.Load(Repo);
        populatedBuilder = GraphFixtures.FillBuilder(loaded);
        ProjectGraph graph = populatedBuilder.Build();
        largestClosureRoot = [GraphFixtures.LargestClosureRoot(graph)];
    }

    /// <summary>
    /// Builds the graph from the project reads, as a run does: registers the projects, connects the references, and builds.
    /// </summary>
    /// <returns>The number of projects in the graph.</returns>
    [Benchmark]
    public int BuildGraphFromReads()
    {
        var findings = new List<Finding>();
        Result<ProjectGraph> graph = new SolutionGraphAssembler(loaded.Model.Projects, loaded.Reads, findings, collectEvidence: false).Build();
        return graph.TryGetValue(out ProjectGraph? built) ? built.Count : -1;
    }

    /// <summary>
    /// Produces the graph from a builder that already holds every project and edge, which isolates the builder's own work.
    /// </summary>
    /// <returns>The number of edges in the graph.</returns>
    [Benchmark]
    public int BuildFromPopulatedBuilder()
    {
        ProjectGraph graph = populatedBuilder.Build();
        return graph.DependenciesOf(0).Length + graph.Count;
    }

    /// <summary>
    /// Computes the closure of the project whose transitive dependencies are the largest set in the solution.
    /// </summary>
    /// <returns>The number of projects in that closure.</returns>
    [Benchmark]
    public int ClosureOfLargestRoot()
    {
        return loaded.Graph.Closure(largestClosureRoot).Count;
    }

    /// <summary>
    /// Computes the closure of every project in turn, which is what a closure filter costs when many rules apply.
    /// </summary>
    /// <returns>The sum of the closure sizes.</returns>
    [Benchmark]
    public int ClosureOfEveryProject()
    {
        int total = 0;
        int[] root = new int[1];
        for (int projectId = 0; projectId < loaded.Graph.Count; projectId++)
        {
            root[0] = projectId;
            total += loaded.Graph.Closure(root).Count;
        }

        return total;
    }

    /// <summary>
    /// Finds every cycle of the graph. The fixtures have none, so this measures the full search.
    /// </summary>
    /// <returns>The number of cycles.</returns>
    [Benchmark]
    public int FindCycles()
    {
        return loaded.Graph.FindCycles().Count;
    }
}

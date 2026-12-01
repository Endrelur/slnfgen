using BenchmarkDotNet.Attributes;
using SlnfGen.Application.Solutions;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures the stage of a run that loads the graphs of the solutions: it reads the solution, reads every project file and
/// builds the graph, exactly as the generate run does before it selects anything.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class GraphLoadingBenchmarks
{
    private LoaderStage stage = null!;

    /// <summary>
    /// Gets or sets the fixture whose graphs are loaded: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Loads the standard configuration and prepares the loader stage that a run uses.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        string configPath = BenchmarkWorkspace.WriteStandardConfig(FixtureFiles.Get(Repo));
        Result<SlnfGenConfig> loaded = new JsonConfigLoader().Load(configPath);
        loaded.TryGetValue(out SlnfGenConfig? config);
        stage = new LoaderStage(config!, new ConfigPathResolver(config!));
    }

    /// <summary>
    /// Loads the graphs of every solution that the configuration uses.
    /// </summary>
    /// <returns>The number of solution graphs loaded, or -1 when the load fails.</returns>
    [Benchmark]
    public int LoadGraphs()
    {
        Result<SolutionGraphSet> graphs = stage.Run();
        return graphs.TryGetValue(out SolutionGraphSet? set) ? set.GraphsBySolution.Count : -1;
    }
}

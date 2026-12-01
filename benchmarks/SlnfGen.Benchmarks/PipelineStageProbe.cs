using SlnfGen.Application.Solutions;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Runs the two stages of the generate pipeline, loading the graphs and then running the filters, several times in one
/// process, so that the stage that accounts for the in-process time can be seen.
/// </summary>
internal static class PipelineStageProbe
{
    /// <summary>
    /// Runs the two real stages three times and prints the time and allocations of each stage.
    /// </summary>
    /// <param name="repo">The fixture name.</param>
    public static void Run(string repo)
    {
        string configPath = BenchmarkWorkspace.WriteStandardConfig(FixtureFiles.Get(repo));
        Result<SlnfGenConfig> loaded = new JsonConfigLoader().Load(configPath);
        loaded.TryGetValue(out SlnfGenConfig? config);
        var paths = new ConfigPathResolver(config!);
        var clock = new PhaseClock();
        var loader = new LoaderStage(config!, paths);
        var runner = new RunnerStage(config!, paths);
        for (int round = 0; round < 3; round++)
        {
            Result<SolutionGraphSet> graphs = loader.Run();
            clock.Mark($"round {round}: load graphs");
            runner.Run(graphs);
            clock.Mark($"round {round}: run filters");
        }
    }
}

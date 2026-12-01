using SlnfGen.Application.Diff;
using SlnfGen.Application.Generate;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Filters;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// The stage of a run that produces every filter over loaded graphs and writes the files, wired with a silent progress
/// reporter.
/// </summary>
internal sealed class RunnerStage(SlnfGenConfig config, ConfigPathResolver paths)
{
    private readonly FilterRunner runner = new(
        new FilterGenerator(
            StageFactory.CreateSelectionResolver(),
            new FilterPersister(new SlnfFileStore(), new FilterDiffer())),
        new NullProgress());

    /// <summary>
    /// Runs every filter over the given graphs and writes the files.
    /// </summary>
    /// <param name="graphs">The graphs loaded by the loader stage.</param>
    public void Run(Result<SolutionGraphSet> graphs)
    {
        graphs.TryGetValue(out SolutionGraphSet? graphSet);
        _ = runner.RunAll(config, graphSet!, paths, writeMode: WriteMode.Write, CancellationToken.None);
    }
}

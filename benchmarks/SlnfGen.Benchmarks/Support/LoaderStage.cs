using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Solutions;

namespace SlnfGen.Benchmarks.Support;

/// <summary>
/// The stage of a run that loads the graphs of the solutions, wired with a silent progress reporter.
/// </summary>
internal sealed class LoaderStage(SlnfGenConfig config, ConfigPathResolver paths)
{
    private readonly SolutionGraphLoader loader = new(new SolutionReader(), new ProjectReferenceReader(), new NullProgress());

    /// <summary>
    /// Loads the graphs of every solution that the configuration uses.
    /// </summary>
    /// <returns>The graphs, or the failure that stopped the load.</returns>
    public Result<SolutionGraphSet> Run()
    {
        return loader.Load(config, paths, parallelism: 1, CancellationToken.None);
    }
}

using SlnfGen.Application.Selection;
using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Benchmarks;

/// <summary>
/// The cold selection phase of a run: decide the projects of each filter and compose the filter content.
/// </summary>
internal static class ColdSelectionPhases
{
    /// <summary>
    /// Selects every filter of the run and prints the phase timing.
    /// </summary>
    /// <param name="reads">The loaded configuration and graph.</param>
    /// <param name="clock">Prints the phase timing.</param>
    /// <returns>The composed filter content, one per filter in configuration order.</returns>
    public static List<SolutionFilter> Run(ColdReadPhases reads, PhaseClock clock)
    {
        var paths = new ConfigPathResolver(reads.Config);
        var resolver = new SelectionResolver();
        var selections = new List<SolutionFilter>();
        foreach (FilterSpec filter in reads.Config.Filters)
        {
            Result<SelectionResult> selection = resolver.Resolve(filter, reads.Graph);
            selection.TryGetValue(out SelectionResult? result);
            IEnumerable<ProjectPath> selected = result!.Projects.ToArray().Select(reads.Graph.PathOf);
            selections.Add(SolutionFilter.Create(solutionPath: paths.SolutionPathInFilter(filter), projects: selected));
        }

        clock.Mark("select (4 filters)");
        return selections;
    }
}

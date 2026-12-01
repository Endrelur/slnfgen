using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Loads one solution for the doctor together with the filters that use it, so that each solution is read once and its
/// filters select against its graph.
/// </summary>
internal sealed class DoctorSolutionLoader(
    ISolutionReader solutionReader,
    IProjectReferenceReader projectReader,
    ISelectionResolver selectionResolver,
    IFilterStore filterStore)
{
    private readonly DoctorGraphLoader graphLoader = new(solutionReader, projectReader);
    private readonly DoctorFilterLoader filterLoader = new(selectionResolver, filterStore);

    /// <summary>
    /// Loads a solution, its graph and the configured filters that use it.
    /// </summary>
    /// <param name="config">The configuration whose filters name the solution.</param>
    /// <param name="paths">Resolves the solution and filter file paths.</param>
    /// <param name="solutionPath">The full path of the solution to load.</param>
    /// <param name="cancellationToken">Stops the reading between projects when cancelled.</param>
    /// <returns>The loaded solution. Its graph is null when the solution or its projects could not be loaded.</returns>
    public DoctorSolution Load(
        SlnfGenConfig config,
        ConfigPathResolver paths,
        ProjectPath solutionPath,
        CancellationToken cancellationToken)
    {
        SolutionLoadOutcome graphLoad = graphLoader.Load(solutionPath, paths.ResolvedProperties, cancellationToken);
        return new DoctorSolution(
            SolutionPath: solutionPath.Value,
            Model: graphLoad.Model,
            Graph: graphLoad.Graph,
            LoadFindings: graphLoad.LoadFindings,
            Filters: filterLoader.LoadUsing(config, paths, solutionPath, graphLoad.Graph));
    }
}

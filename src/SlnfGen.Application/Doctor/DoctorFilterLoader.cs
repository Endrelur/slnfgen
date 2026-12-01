using SlnfGen.Application.Solutions;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Loads the filters for the doctor: where each filter file is, what its rules select and what its file on disk lists.
/// </summary>
internal sealed class DoctorFilterLoader(ISelectionResolver selectionResolver, IFilterStore filterStore)
{
    /// <summary>
    /// Loads every filter of the configuration that uses one solution, in configuration order.
    /// </summary>
    /// <param name="config">The configuration whose filters are checked.</param>
    /// <param name="paths">Resolves where the solutions and filter files are.</param>
    /// <param name="solutionPath">The full path of the solution whose filters are wanted.</param>
    /// <param name="graph">The graph of that solution, or null when the solution could not be loaded.</param>
    /// <returns>The filters of the solution.</returns>
    public List<DoctorFilter> LoadUsing(
        SlnfGenConfig config,
        ConfigPathResolver paths,
        ProjectPath solutionPath,
        ProjectGraph? graph)
    {
        List<DoctorFilter> filters = [];
        foreach (FilterSpec filter in config.Filters)
        {
            if (paths.SolutionPathOf(filter).Equals(solutionPath))
            {
                filters.Add(Load(filter, paths, graph));
            }
        }

        return filters;
    }

    private DoctorFilter Load(FilterSpec filter, ConfigPathResolver paths, ProjectGraph? graph)
    {
        ProjectPath outputPath = paths.OutputPathOf(filter);
        Result<SolutionFilter> existingFilter = filterStore.Read(outputPath.Value);
        return new DoctorFilter(
            Spec: filter,
            OutputPath: outputPath.Value,
            Selection: SelectionFor(filter, graph),
            ExistingFilter: existingFilter);
    }

    private Result<SelectionResult>? SelectionFor(FilterSpec filter, ProjectGraph? graph)
    {
        if (graph is null)
        {
            return null;
        }

        return selectionResolver.Resolve(filter, graph);
    }
}

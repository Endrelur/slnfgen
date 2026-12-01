using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Doctor;

/// <summary>
/// Everything doctor loaded for a run, so that every check reads the same snapshot of the configuration, solutions and
/// filter files.
/// </summary>
/// <param name="ConfigPath">The full path of the configuration file that was checked.</param>
/// <param name="Config">The loaded configuration, or the failure that stopped the loading. When it failed,
/// Solutions is empty.</param>
/// <param name="Solutions">Each solution the filters use, loaded once, in the order the filters first name
/// them.</param>
public sealed record DoctorContext(
    string ConfigPath,
    Result<SlnfGenConfig> Config,
    IReadOnlyList<DoctorSolution> Solutions)
{
    /// <summary>
    /// Gets every filter of every solution, in configuration order, so that each filter check walks the same list.
    /// </summary>
    public IReadOnlyList<DoctorFilter> AllFilters => [.. Solutions.SelectMany(solution => solution.Filters)];
}

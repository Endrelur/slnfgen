using SlnfGen.Application.Generate;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Doctor;

/// <summary>
/// Loads everything the doctor checks read, so that the checks see one snapshot and never touch the disk themselves.
/// </summary>
internal sealed class DoctorContextBuilder(IConfigLoader configLoader, DoctorSolutionLoader solutionLoader)
{
    /// <summary>
    /// Loads the configuration, then each solution that its filters use, once per solution.
    /// </summary>
    /// <param name="configPath">The full path of the configuration file.</param>
    /// <param name="cancellationToken">Stops the loading between solutions when cancelled.</param>
    /// <returns>The context. It has no solutions when the configuration cannot be loaded.</returns>
    public DoctorContext Build(string configPath, CancellationToken cancellationToken)
    {
        Result<SlnfGenConfig> config = configLoader.Load(configPath);
        if (!config.TryGetValue(out SlnfGenConfig? loadedConfig))
        {
            return new DoctorContext(ConfigPath: configPath, Config: config, Solutions: []);
        }

        ConfigPathResolver paths = new(loadedConfig);
        List<DoctorSolution> solutions = [];
        foreach (ProjectPath solutionPath in paths.SolutionPathsOf(loadedConfig.Filters).Distinct())
        {
            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }

            solutions.Add(solutionLoader.Load(loadedConfig, paths, solutionPath, cancellationToken));
        }

        return new DoctorContext(ConfigPath: configPath, Config: config, Solutions: solutions);
    }
}

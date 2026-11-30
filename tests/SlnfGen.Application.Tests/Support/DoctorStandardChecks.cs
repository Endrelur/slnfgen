using SlnfGen.Application.Doctor;
using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Lists every doctor check that the application registers, in registration order, wired to a bench's probes.
/// </summary>
internal static class DoctorStandardChecks
{
    /// <summary>
    /// Runs the doctor use case with every registered check against the bench's configured filters.
    /// </summary>
    /// <param name="bench">The bench whose substitutes and probes the run uses.</param>
    /// <returns>The report.</returns>
    public static DoctorReport Run(DoctorTestBench bench)
    {
        return DoctorRuns.Execute(bench, For(bench.Probes));
    }

    /// <summary>
    /// Creates every doctor check, in the order that the composition root registers them.
    /// </summary>
    /// <param name="probes">The environment and file system substitutes the checks read.</param>
    /// <returns>The checks.</returns>
    public static IEnumerable<IDoctorCheck> For(DoctorProbes probes)
    {
        return
        [
            new EnvironmentCheck(probes.Environment),
            new ConfigCheck(),
            new SolutionCheck(),
            new ProjectFilesExistCheck(probes.FileSystem),
            new GraphCheck(),
            new FilterPatternsCheck(),
            new ExclusionImpactCheck(),
            new OutputDirectoryCheck(probes.FileSystem),
            new StaleFilterCheck(),
        ];
    }
}

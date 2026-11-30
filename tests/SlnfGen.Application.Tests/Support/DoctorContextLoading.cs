using SlnfGen.Application.Doctor;
using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Runs the real context loading against a bench's substitutes, so that doctor tests load a context the way the use case
/// does.
/// </summary>
internal static class DoctorContextLoading
{
    /// <summary>
    /// Loads the context of the configuration the bench's loader returns.
    /// </summary>
    /// <param name="ports">The bench whose substitutes answer the reads.</param>
    /// <param name="cancellationToken">The token the loading observes.</param>
    /// <returns>The loaded context.</returns>
    public static DoctorContext Load(GenerateTestBench ports, CancellationToken cancellationToken)
    {
        var solutionLoader = new DoctorSolutionLoader(
            solutionReader: ports.SolutionReader,
            projectReader: ports.ProjectReader,
            selectionResolver: new SelectionResolver(),
            filterStore: ports.FilterStore);
        var builder = new DoctorContextBuilder(configLoader: ports.ConfigLoader, solutionLoader: solutionLoader);
        return builder.Build(TestConfig.ConfigPath, cancellationToken);
    }
}

using SlnfGen.Application.Doctor;
using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Doctor;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds the real doctor loading and use case over a bench's substitutes, so that doctor tests run the same wiring the
/// composition root uses, with the real selection.
/// </summary>
internal static class DoctorWiring
{
    /// <summary>
    /// Loads the context of the configuration the bench's loader returns.
    /// </summary>
    /// <param name="ports">The bench whose substitutes answer the reads.</param>
    /// <param name="cancellationToken">The token the loading observes.</param>
    /// <returns>The loaded context.</returns>
    public static DoctorContext LoadContext(GenerateTestBench ports, CancellationToken cancellationToken)
    {
        var solutionLoader = new DoctorSolutionLoader(
            solutionReader: ports.SolutionReader,
            projectReader: ports.ProjectReader,
            selectionResolver: new SelectionResolver(),
            filterStore: ports.FilterStore);
        var builder = new DoctorContextBuilder(configLoader: ports.ConfigLoader, solutionLoader: solutionLoader);
        return builder.Build(TestConfig.ConfigPath, cancellationToken);
    }

    /// <summary>
    /// Creates the doctor use case over a bench's substitutes.
    /// </summary>
    /// <param name="ports">The bench whose substitutes answer the reads.</param>
    /// <param name="checks">The checks the use case runs, in order.</param>
    /// <returns>The use case.</returns>
    public static DoctorUseCase CreateUseCase(GenerateTestBench ports, IEnumerable<IDoctorCheck> checks)
    {
        return new DoctorUseCase(
            configLoader: ports.ConfigLoader,
            solutionReader: ports.SolutionReader,
            projectReferenceReader: ports.ProjectReader,
            selectionResolver: new SelectionResolver(),
            filterStore: ports.FilterStore,
            checks: checks);
    }
}

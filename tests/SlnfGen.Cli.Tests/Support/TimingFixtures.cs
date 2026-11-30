using NSubstitute;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Results;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Builds the inner use cases and requests that the timing decorator tests wrap, so that each test states only what it checks.
/// </summary>
internal static class TimingFixtures
{
    /// <summary>
    /// Creates a generate use case that returns the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    /// <returns>The use case.</returns>
    public static IGenerateFiltersUseCase GenerateReturning(Result<GenerationReport> result)
    {
        IGenerateFiltersUseCase useCase = Substitute.For<IGenerateFiltersUseCase>();
        useCase.Execute(Arg.Any<GenerateRequest>(), Arg.Any<CancellationToken>()).Returns(result);
        return useCase;
    }

    /// <summary>
    /// Creates a doctor use case that returns the result for every call.
    /// </summary>
    /// <param name="result">The result to return.</param>
    /// <returns>The use case.</returns>
    public static IDoctorUseCase DoctorReturning(Result<DoctorReport> result)
    {
        IDoctorUseCase useCase = Substitute.For<IDoctorUseCase>();
        useCase.Execute(Arg.Any<DoctorRequest>(), Arg.Any<CancellationToken>()).Returns(result);
        return useCase;
    }

    /// <summary>
    /// Creates a generate request that writes the filters of a configuration file.
    /// </summary>
    /// <param name="configPath">The configuration file the request names.</param>
    /// <returns>The request.</returns>
    public static GenerateRequest GenerateRequestFor(string configPath = "slnfgen.json")
    {
        return new GenerateRequest(configPath, DryRun: false, ShowDiff: false, CheckOnly: false, Parallelism: 1);
    }
}

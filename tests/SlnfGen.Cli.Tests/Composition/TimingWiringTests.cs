using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the composition root wraps the generate and doctor use cases with their timing decorators, and registers the
/// timings the decorators write.
/// </summary>
public sealed class TimingWiringTests
{
    [Fact]
    public void AddCli_WrapsTheGenerateUseCaseWithItsTimingDecorator()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IGenerateFiltersUseCase>().ShouldBeOfType<TimedGenerateFiltersUseCase>();
    }

    [Fact]
    public void AddCli_WrapsTheDoctorUseCaseWithItsTimingDecorator()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IDoctorUseCase>().ShouldBeOfType<TimedDoctorUseCase>();
    }

    [Fact]
    public void AddCli_RegistersTheTimingsThatTheDecoratorsWriteAndTheRendererReads()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IRunTimings>().ShouldBeAssignableTo<IRunTimingRecorder>();
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSlnfGen();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}

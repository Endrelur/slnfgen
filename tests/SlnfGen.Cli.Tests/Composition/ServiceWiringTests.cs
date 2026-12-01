using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Cli.Composition;
using SlnfGen.Cli.Progress;
using SlnfGen.Cli.Rendering.Generate;
using SlnfGen.Contracts.Progress;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks that the Cli layer wires the decorators, the progress reporter, and the renderers into the container the way the
/// commands expect.
/// </summary>
public sealed class ServiceWiringTests
{
    [Fact]
    public void AddCli_ProgressReportsGoToTheSwitchableReporter()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetRequiredService<IProgressReporter>().ShouldBeAssignableTo<ISwitchableProgressReporter>();
    }

    [Fact]
    public void AddCli_RegistersOneRendererPerFormatForEachReport()
    {
        using ServiceProvider provider = BuildProvider();

        provider.GetServices<IGenerateReportRenderer>().Count().ShouldBe(2);
    }

    private static ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddSlnfGen();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}

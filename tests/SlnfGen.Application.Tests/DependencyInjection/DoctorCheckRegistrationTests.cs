using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.Application.DependencyInjection;
using SlnfGen.Application.Doctor;
using SlnfGen.Contracts.Doctor;
using Xunit;

namespace SlnfGen.Application.Tests.DependencyInjection;

public sealed class DoctorCheckRegistrationTests
{
    [Fact]
    public void AddApplication_DoctorChecksAreRegisteredInReportOrder()
    {
        var services = new ServiceCollection();

        services.AddApplication();

        services.Where(descriptor => descriptor.ServiceType == typeof(IDoctorCheck))
            .Select(descriptor => descriptor.ImplementationType!.Name)
            .ToArray()
            .ShouldBe(
            [
                nameof(EnvironmentCheck),
                nameof(ConfigCheck),
                nameof(SolutionCheck),
                nameof(ProjectFilesExistCheck),
                nameof(GraphCheck),
                nameof(FilterPatternsCheck),
                nameof(ExclusionImpactCheck),
                nameof(OutputDirectoryCheck),
                nameof(StaleFilterCheck),
            ]);
    }
}

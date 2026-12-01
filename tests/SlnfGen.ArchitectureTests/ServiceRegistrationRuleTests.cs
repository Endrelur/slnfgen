using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using SlnfGen.Cli.Composition;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Contracts.Generate;
using Spectre.Console.Cli;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks the registration rule over the whole composed container: every descriptor, including the decorated ones, names an
/// interface that the rule allows. A registration of a concrete type, or of an interface from a layer the rule does not
/// name, fails the test with the service type in the message.
/// </summary>
public sealed class ServiceRegistrationRuleTests
{
    private static readonly string[] FrameworkNamespacePrefixes = ["Spectre.Console", "System", "Microsoft"];

    [Fact]
    public void EveryDescriptorOfTheComposedContainerNamesAnAllowedServiceType()
    {
        ServiceCollection services = ComposeProgram();

        string[] disallowedServiceTypes = services
            .Where(descriptor => !IsAllowedServiceType(descriptor.ServiceType))
            .Select(descriptor => descriptor.ServiceType.FullName ?? descriptor.ServiceType.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        disallowedServiceTypes.ShouldBeEmpty("service types that are neither contracts nor allowed framework types");
    }

    [Fact]
    public void DecoratedUseCasesStillRegisterTheirContracts()
    {
        ServiceCollection services = ComposeProgram();

        services.Count(descriptor => descriptor.ServiceType == typeof(IGenerateFiltersUseCase)).ShouldBe(1);
        services.Count(descriptor => descriptor.ServiceType == typeof(IDoctorUseCase)).ShouldBe(1);
    }

    private static ServiceCollection ComposeProgram()
    {
        var services = new ServiceCollection();
        services.AddSlnfGen();
        CommandAppFactory.Create(services);
        return services;
    }

    private static bool IsAllowedServiceType(Type serviceType)
    {
        if (typeof(ICommand).IsAssignableFrom(serviceType))
        {
            return true;
        }

        if (IsFrameworkType(serviceType))
        {
            return true;
        }

        return serviceType.IsInterface && (IsContract(serviceType) || IsCliSeam(serviceType));
    }

    private static bool IsContract(Type serviceType)
    {
        return serviceType.Assembly == Layers.Named("Contracts").Assembly;
    }

    private static bool IsCliSeam(Type serviceType)
    {
        return serviceType.Assembly == Layers.Named("Cli").Assembly;
    }

    private static bool IsFrameworkType(Type serviceType)
    {
        string? serviceNamespace = serviceType.Namespace;
        return serviceNamespace is not null
            && FrameworkNamespacePrefixes.Any(prefix => serviceNamespace.StartsWith(prefix, StringComparison.Ordinal));
    }
}

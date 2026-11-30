using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that the implementations of the Application and Infrastructure layers are internal, so that the only public type in
/// each of them is the extension class that registers it with the service collection.
/// </summary>
public sealed class InternalImplementationTests
{
    [Theory]
    [InlineData("Application", "SlnfGen.Application.DependencyInjection.ApplicationServiceCollectionExtensions")]
    [InlineData("Infrastructure", "SlnfGen.Infrastructure.DependencyInjection.InfrastructureServiceCollectionExtensions")]
    public void TheOnlyVisibleTypeIsTheStaticRegistrationExtensionClass(string layerName, string expectedTypeName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] visibleTypeNames = layer.Assembly.GetTypes()
            .Where(type => type.IsVisible)
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        visibleTypeNames.ShouldBe([expectedTypeName], $"the public types of {layer.Name}");
    }

    [Theory]
    [InlineData("Application", "SlnfGen.Application.DependencyInjection.ApplicationServiceCollectionExtensions")]
    [InlineData("Infrastructure", "SlnfGen.Infrastructure.DependencyInjection.InfrastructureServiceCollectionExtensions")]
    public void TheVisibleTypeIsAStaticClassNamedAsARegistrationExtension(string layerName, string expectedTypeName)
    {
        Type extensionType = Layers.Named(layerName).Assembly.GetType(expectedTypeName, throwOnError: true)!;

        extensionType.IsAbstract.ShouldBeTrue("a static class is abstract and sealed");
        extensionType.IsSealed.ShouldBeTrue("a static class is abstract and sealed");
        extensionType.Name.ShouldEndWith("ServiceCollectionExtensions");
    }
}

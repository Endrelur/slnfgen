using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks which third-party assemblies each layer links, as design.md states: the domain and the contracts link no package,
/// application and infrastructure link only the dependency injection abstractions, and the presentation and host packages
/// stay in the Cli.
/// </summary>
public sealed class ExternalAssemblyRulesTests
{
    private const string FrameworkPrefix = "System";
    private const string FrameworkCoreName = "netstandard";
    private const string SharedFrameworkCoreName = "mscorlib";

    private static readonly string[] PresentationAndHostAssemblies =
    [
        "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.Hosting",
        "Spectre.Console",
        "Spectre.Console.Cli",
    ];

    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    public void PureLayersLinkOnlyTheFrameworkAndTheirOwnLayers(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] packageReferences = ReferencedAssemblyNames(layer)
            .Where(name => !name.StartsWith("SlnfGen.", StringComparison.Ordinal))
            .Where(name => !IsFrameworkAssembly(name))
            .Order(StringComparer.Ordinal)
            .ToArray();

        packageReferences.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    public void ServiceAndAdapterLayersDoNotLinkTheHostOrThePresentationPackages(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] forbiddenReferences = ReferencedAssemblyNames(layer)
            .Where(name => PresentationAndHostAssemblies.Contains(name, StringComparer.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToArray();

        forbiddenReferences.ShouldBeEmpty();
    }

    private static IEnumerable<string> ReferencedAssemblyNames(LayerInfo layer)
    {
        return layer.Assembly.GetReferencedAssemblies()
            .Select(assemblyName => assemblyName.Name)
            .OfType<string>();
    }

    private static bool IsFrameworkAssembly(string name)
    {
        return name.StartsWith(FrameworkPrefix, StringComparison.Ordinal)
            || name is FrameworkCoreName or SharedFrameworkCoreName;
    }
}

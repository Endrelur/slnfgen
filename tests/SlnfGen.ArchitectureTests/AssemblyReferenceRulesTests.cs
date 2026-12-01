using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks the layer references that each compiled assembly records, so that a reference added without a project file entry
/// is also caught, and so that the rule covers what the compiler actually linked.
/// </summary>
public sealed class AssemblyReferenceRulesTests
{
    [Theory]
    [MemberData(nameof(Layers.DependencyCases), MemberType = typeof(Layers))]
    public void CompiledAssemblyReferencesMatchTheDependencyRules(string layerName, string[] allowedLayers)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] referencedLayers = layer.Assembly.GetReferencedAssemblies()
            .Select(assemblyName => assemblyName.Name)
            .OfType<string>()
            .Where(name => name.StartsWith("SlnfGen.", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToArray();

        referencedLayers.ShouldBe(allowedLayers.Select(name => "SlnfGen." + name).Order(StringComparer.Ordinal).ToArray());
    }
}

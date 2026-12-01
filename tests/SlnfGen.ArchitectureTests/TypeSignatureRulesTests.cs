using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that the types of each layer name only types from the layers it may depend on, in their base types, interfaces and
/// member signatures. A type from a layer that is not allowed cannot appear there even if the reference was added by hand.
/// </summary>
public sealed class TypeSignatureRulesTests
{
    [Theory]
    [MemberData(nameof(Layers.DependencyCases), MemberType = typeof(Layers))]
    public void TypeSignaturesNameOnlyTheLayersTheLayerMayDependOn(string layerName, string[] allowedLayers)
    {
        LayerInfo layer = Layers.Named(layerName);
        HashSet<string> permittedLayers = [layer.Name, .. allowedLayers];

        string[] violations = layer.Assembly.GetTypes()
            .SelectMany(type => TypeReferences.Of(type).Select(referenced => (type, referenced)))
            .Where(pair => IsSlnfGenType(pair.referenced))
            .Where(pair => !permittedLayers.Contains(LayerNameOf(pair.referenced.Namespace!)))
            .Select(pair => $"{pair.type.FullName} names {pair.referenced.FullName}")
            .Order(StringComparer.Ordinal)
            .ToArray();

        violations.ShouldBeEmpty();
    }

    private static bool IsSlnfGenType(Type type)
    {
        return type.Namespace is not null && type.Namespace.StartsWith("SlnfGen.", StringComparison.Ordinal);
    }

    private static string LayerNameOf(string namespaceName)
    {
        return namespaceName.Split('.')[1];
    }
}

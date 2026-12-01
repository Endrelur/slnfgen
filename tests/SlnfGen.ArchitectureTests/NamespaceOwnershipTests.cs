using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that every type in a SlnfGen namespace is declared in the assembly of that layer, so that a namespace cannot be
/// used to hide a type in the wrong layer.
/// </summary>
public sealed class NamespaceOwnershipTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    [InlineData("Cli")]
    public void TypesInASlnfGenNamespaceAreDeclaredByTheLayerThatOwnsIt(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] misplacedTypes = layer.Assembly.GetTypes()
            .Where(type => type.Namespace is not null && type.Namespace.StartsWith("SlnfGen.", StringComparison.Ordinal))
            .Where(type => !string.Equals(LayerNameOf(type.Namespace!), layer.Name, StringComparison.Ordinal))
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        misplacedTypes.ShouldBeEmpty($"types declared in {layer.Name} but placed in another layer's namespace");
    }

    private static string LayerNameOf(string namespaceName)
    {
        return namespaceName.Split('.')[1];
    }
}

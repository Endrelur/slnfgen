using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that every public member of the Domain and the Contracts has a summary in the generated XML documentation. Members
/// that share a documentation name, such as overloads, are compared by count, because each overload has its own entry.
/// </summary>
public sealed class PublicMemberSummaryTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    public void EveryPublicMemberHasASummaryInTheDocumentationFile(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);
        var documentation = DocumentationIndex.Of(layer);

        string[] undocumentedMembers = layer.Assembly.GetTypes()
            .Where(type => type.IsVisible && AuthoredTypes.Is(type))
            .SelectMany(type => UndocumentedMembers.Of(type, documentation))
            .Order(StringComparer.Ordinal)
            .ToArray();

        undocumentedMembers.ShouldBeEmpty($"public members of {layer.Name} without a non-empty summary");
    }
}

using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that every type of every product layer has a non-empty summary in the generated XML documentation, including the
/// internal and nested types that the compiler does not check. The summary is the purpose of the type, so the test only sees
/// that one is present.
/// </summary>
public sealed class TypeSummaryTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    [InlineData("Cli")]
    public void EveryTypeHasASummaryInTheDocumentationFile(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);
        File.Exists(layer.DocumentationFilePath).ShouldBeTrue($"the documentation file of {layer.Name}");
        var documentation = DocumentationIndex.Of(layer);

        string[] undocumentedTypes = layer.Assembly.GetTypes()
            .Where(AuthoredTypes.Is)
            .Where(type => documentation.CountWithSummary(DocumentationNames.OfType(type)) != 1)
            .Select(type => type.FullName ?? type.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        undocumentedTypes.ShouldBeEmpty($"types of {layer.Name} without a non-empty summary");
    }
}

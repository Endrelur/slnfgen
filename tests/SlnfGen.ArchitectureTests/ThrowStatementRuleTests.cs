using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks the Result convention in the layers that must not throw: failures are returned as Result values, so the Domain,
/// Contracts and Application sources contain no throw statement and no throw expression.
/// </summary>
public sealed class ThrowStatementRuleTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    [InlineData("Application")]
    public void NoSourceFileThrows(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] throwingLocations = SourceFileReader.Of(layer)
            .SelectMany(file => file.Root.DescendantNodes()
                .Where(node => node is ThrowStatementSyntax or ThrowExpressionSyntax)
                .Select(node => file.Describe(node, "throw")))
            .ToArray();

        throwingLocations.ShouldBeEmpty("return a Result failure instead of throwing");
    }
}

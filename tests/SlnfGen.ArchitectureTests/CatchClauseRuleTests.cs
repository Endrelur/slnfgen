using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks where exceptions may be caught. Domain, Contracts and Application never catch. Infrastructure catches only in its
/// boundary helper, which converts the known failures into Result values. The Cli catches nowhere: its last-resort handler is
/// the one the command framework calls, so it does not need a catch clause.
/// </summary>
public sealed class CatchClauseRuleTests
{
    private static readonly string BoundaryHelperPath = Path.Combine("ErrorMapping", "BoundaryGuard.cs");

    [Theory]
    [InlineData("Domain")]
    [InlineData("Contracts")]
    [InlineData("Application")]
    [InlineData("Cli")]
    public void NoSourceFileCatchesAnException(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] catchingFiles = FilesWithCatchClauses(layer);

        catchingFiles.ShouldBeEmpty($"{layer.Name} must not catch exceptions");
    }

    [Fact]
    public void InfrastructureCatchesOnlyInTheBoundaryHelper()
    {
        LayerInfo layer = Layers.Named("Infrastructure");

        string[] catchingFiles = FilesWithCatchClauses(layer);

        catchingFiles.ShouldBe([BoundaryHelperPath]);
    }

    private static string[] FilesWithCatchClauses(LayerInfo layer)
    {
        return SourceFileReader.Of(layer)
            .Where(file => file.Root.DescendantNodes().OfType<CatchClauseSyntax>().Any())
            .Select(file => file.RelativePath)
            .ToArray();
    }
}

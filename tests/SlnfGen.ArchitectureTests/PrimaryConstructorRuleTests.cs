using Microsoft.CodeAnalysis.CSharp.Syntax;
using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that the classes, records and structs of the Application, Infrastructure and Cli layers take their dependencies in
/// a primary constructor. IDE0290 does not report internal types, so this rule reads the source and reports an explicit
/// instance constructor as a failure.
/// </summary>
public sealed class PrimaryConstructorRuleTests
{
    private const string StaticModifier = "static";

    [Theory]
    [InlineData("Application")]
    [InlineData("Infrastructure")]
    [InlineData("Cli")]
    public void NoTypeDeclaresAnExplicitInstanceConstructor(string layerName)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] explicitConstructors = SourceFileReader.Of(layer)
            .SelectMany(file => file.Root.DescendantNodes()
                .OfType<ConstructorDeclarationSyntax>()
                .Where(constructor => !constructor.Modifiers.Any(modifier => string.Equals(modifier.ValueText, StaticModifier, StringComparison.Ordinal)))
                .Select(constructor => file.Describe(constructor, $"explicit constructor of {TypeNameOf(constructor)}")))
            .ToArray();

        explicitConstructors.ShouldBeEmpty("use a primary constructor, or name a field for a value that must be transformed");
    }

    private static string TypeNameOf(ConstructorDeclarationSyntax constructor)
    {
        return constructor.Parent is TypeDeclarationSyntax type ? type.Identifier.ValueText : "unknown type";
    }
}

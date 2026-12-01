using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using System.Xml.Linq;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that each layer project references only the layers the dependency rules allow, as the project files declare them.
/// </summary>
public sealed class ProjectReferenceRulesTests
{
    [Theory]
    [MemberData(nameof(Layers.DependencyCases), MemberType = typeof(Layers))]
    public void ProjectReferencesMatchTheDependencyRules(string layerName, string[] allowedLayers)
    {
        LayerInfo layer = Layers.Named(layerName);

        string[] actualReferences = ReadProjectReferenceNames(layer.ProjectFilePath);
        string[] expectedReferences = allowedLayers.Select(name => "SlnfGen." + name).Order(StringComparer.Ordinal).ToArray();

        actualReferences.ShouldBe(expectedReferences);
    }

    private static string[] ReadProjectReferenceNames(string projectFilePath)
    {
        var project = XDocument.Load(projectFilePath);
        IEnumerable<string?> includePaths = project
            .Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")?.Value);

        return includePaths
            .Select(ProjectNameFromIncludePath)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    private static string ProjectNameFromIncludePath(string? includePath)
    {
        string forwardSlashPath = (includePath ?? string.Empty).Replace('\\', '/');
        return Path.GetFileNameWithoutExtension(forwardSlashPath);
    }
}

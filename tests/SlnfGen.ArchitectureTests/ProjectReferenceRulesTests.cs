using Shouldly;
using System.Xml.Linq;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that each layer project references only the layers the dependency rules allow.
/// </summary>
public sealed class ProjectReferenceRulesTests
{
    public static TheoryData<string, string[]> AllowedProjectReferences =>
        new()
        {
            { "SlnfGen.Domain", [] },
            { "SlnfGen.Contracts", ["SlnfGen.Domain"] },
            { "SlnfGen.Application", ["SlnfGen.Contracts", "SlnfGen.Domain"] },
            { "SlnfGen.Infrastructure", ["SlnfGen.Contracts", "SlnfGen.Domain"] },
            { "SlnfGen.Cli", ["SlnfGen.Application", "SlnfGen.Contracts", "SlnfGen.Domain", "SlnfGen.Infrastructure"] },
        };

    [Theory]
    [MemberData(nameof(AllowedProjectReferences))]
    public void ProjectReferencesMatchTheDependencyRules(string projectName, string[] allowedReferences)
    {
        string projectFilePath = Path.Combine(FindRepositoryRoot(), "src", projectName, projectName + ".csproj");

        string[] actualReferences = ReadProjectReferenceNames(projectFilePath);

        actualReferences.ShouldBe(allowedReferences.Order(StringComparer.Ordinal).ToArray());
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

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "global.json")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new DirectoryNotFoundException("global.json was not found above the test output.");
    }
}

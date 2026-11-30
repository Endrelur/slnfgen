using Shouldly;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Documentation;

/// <summary>
/// Checks that every configuration example in the README and the docs folder loads with the real config loader and uses
/// only the properties of the schema, so that a documented example cannot drift from the format.
/// </summary>
public sealed class DocExamplesTests
{
    /// <summary>
    /// Lists the configuration examples of the README and the docs folder.
    /// </summary>
    /// <returns>The label of each example and its JSON text.</returns>
    public static TheoryData<string, string> ConfigExamples()
    {
        var examples = new TheoryData<string, string>();
        foreach (string documentPath in ExampleDocumentPaths())
        {
            string documentName = Path.GetFileName(documentPath);
            IReadOnlyList<string> documentExamples = MarkdownText.ConfigExamples(File.ReadAllText(documentPath));
            for (int index = 0; index < documentExamples.Count; index++)
            {
                examples.Add($"{documentName} example {index + 1}", documentExamples[index]);
            }
        }

        return examples;
    }

    [Fact]
    public void ConfigExamples_AreFoundInTheDocumentation()
    {
        ConfigExamples().Count.ShouldBeGreaterThan(expected: 0);
    }

    [Theory]
    [MemberData(nameof(ConfigExamples))]
    public void ConfigExample_LoadsWithTheConfigLoader(string label, string json)
    {
        ConfigExampleChecks.LoadFilterCount(json).ShouldBeGreaterThan(expected: 0, customMessage: label);
    }

    [Theory]
    [MemberData(nameof(ConfigExamples))]
    public void ConfigExample_UsesOnlyDeclaredProperties(string label, string json)
    {
        ConfigExampleChecks.UndeclaredPaths(json).ShouldBeEmpty(customMessage: label);
    }

    private static IEnumerable<string> ExampleDocumentPaths()
    {
        return [RepositoryFiles.PathOf("README.md"), .. MarkdownDocuments.DocsFolderPaths()];
    }
}

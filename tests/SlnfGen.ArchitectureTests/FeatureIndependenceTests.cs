using Shouldly;
using SlnfGen.ArchitectureTests.Support;
using Xunit;

namespace SlnfGen.ArchitectureTests;

/// <summary>
/// Checks that the doctor and generate features of the application layer do not import each other, so that a change to
/// one of them never needs a change to the other. Both may use the shared solution loading in Application.Solutions.
/// </summary>
public sealed class FeatureIndependenceTests
{
    [Theory]
    [InlineData("Doctor", "Generate")]
    [InlineData("Generate", "Doctor")]
    public void FeatureFolderDoesNotImportTheOtherFeature(string feature, string otherFeature)
    {
        string featureFolder = Path.Combine(ApplicationFolder(), feature);
        string forbiddenUsing = $"using SlnfGen.Application.{otherFeature};";

        string[] offenders = Directory.EnumerateFiles(featureFolder, "*.cs", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains(forbiddenUsing, StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(featureFolder, path))
            .ToArray();

        offenders.ShouldBeEmpty($"files in Application/{feature} that import Application.{otherFeature}");
    }

    private static string ApplicationFolder()
    {
        return Path.GetDirectoryName(Layers.Named("Application").ProjectFilePath)!;
    }
}

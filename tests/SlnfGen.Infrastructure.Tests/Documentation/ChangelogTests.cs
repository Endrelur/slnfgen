using Shouldly;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Documentation;

/// <summary>
/// Checks the Unreleased section of the changelog (accuracy-gaps scenario 73): the heading carries no version and no date, the
/// section has the Added, Changed and Fixed headings, and it names the findings and the configuration options of this release.
/// </summary>
public sealed class ChangelogTests
{
    private const string UnreleasedHeading = "## [Unreleased]";

    [Fact]
    public void Unreleased_HeadingCarriesNoVersionAndNoDate()
    {
        Unreleased().Heading.ShouldBe(UnreleasedHeading);
    }

    [Theory]
    [InlineData("### Added")]
    [InlineData("### Changed")]
    [InlineData("### Fixed")]
    public void Unreleased_HasTheHeading(string heading)
    {
        Unreleased().Body.Split('\n').ShouldContain(line => line.TrimEnd() == heading);
    }

    [Theory]
    [InlineData("GEN008")]
    [InlineData("GEN009")]
    [InlineData("GEN010")]
    [InlineData("operatingSystems")]
    [InlineData("msbuildSdks")]
    public void Unreleased_NamesTheFindingOrOption(string name)
    {
        Unreleased().Body.ShouldContain(name, customMessage: $"the Unreleased section must mention {name}");
    }

    /// <summary>
    /// Reads the Unreleased section: its heading line and the lines below it, up to the next second-level heading.
    /// </summary>
    /// <returns>The heading and the body.</returns>
    private static (string Heading, string Body) Unreleased()
    {
        string[] lines = File.ReadAllLines(RepositoryFiles.PathOf("CHANGELOG.md"));
        int start = Array.FindIndex(lines, line => line.StartsWith("## [Unreleased", StringComparison.Ordinal));
        start.ShouldBeGreaterThanOrEqualTo(0, customMessage: "the changelog has an Unreleased section");
        int next = Array.FindIndex(lines, start + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
        int end = next < 0 ? lines.Length : next;
        return (lines[start], string.Join('\n', lines[(start + 1)..end]));
    }
}

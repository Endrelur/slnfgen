using Shouldly;
using SlnfGen.TestSupport;
using System.Globalization;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Documentation;

/// <summary>
/// Checks the notes of the release in the changelog: the section of the version in <c>Directory.Build.props</c> has a version
/// heading with a date, the Added, Changed and Fixed headings, and it names the findings and the configuration options of
/// the release. The version is read from the build, so the test does not change when the version does.
/// </summary>
public sealed class ChangelogTests
{
    [Fact]
    public void Release_HeadingCarriesTheVersionAndADate()
    {
        string heading = Release().Heading;
        string prefix = "## [" + Version() + "] - ";
        heading.ShouldStartWith(prefix);
        DateOnly.TryParseExact(heading[prefix.Length..], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            .ShouldBeTrue(customMessage: "the release heading has a date as yyyy-MM-dd");
    }

    [Theory]
    [InlineData("### Added")]
    [InlineData("### Changed")]
    [InlineData("### Fixed")]
    public void Release_HasTheHeading(string heading)
    {
        Release().Body.Split('\n').ShouldContain(line => line.TrimEnd() == heading);
    }

    [Theory]
    [InlineData("GEN008")]
    [InlineData("GEN009")]
    [InlineData("GEN010")]
    [InlineData("operatingSystems")]
    [InlineData("msbuildSdks")]
    public void Release_NamesTheFindingOrOption(string name)
    {
        Release().Body.ShouldContain(name, customMessage: $"the release section must mention {name}");
    }

    [Fact]
    public void Release_StartsWithWhatChangesForTheUser()
    {
        // The first paragraph tells a user why the filters change and what to do, in the words the release promises.
        const string opening = "Closures can grow again (frameworks, configurations, platforms, operating systems, SDK-defined properties with "
            + "`msbuildSdks`, named lists, wildcard imports); a few extras that 0.2.0 kept under undecidable conditions are gone; "
            + "run `slnfgen generate` and commit the result; `--check` fails until you do.";
        string firstParagraph = string.Join(' ', Release().Body.Split('\n').SkipWhile(string.IsNullOrWhiteSpace).TakeWhile(line => !string.IsNullOrWhiteSpace(line)).Select(line => line.Trim()));

        firstParagraph.ShouldStartWith(opening);
    }

    [Theory]
    [InlineData("`GEN007` no longer lists")]
    [InlineData("100,000 folders")]
    [InlineData("each evaluation")]
    [InlineData("carriage return")]
    public void Release_NamesTheHardening(string text)
    {
        Release().Body.ShouldContain(text, customMessage: $"the release section must mention {text}");
    }

    /// <summary>
    /// Reads the version of the build from <c>Directory.Build.props</c>.
    /// </summary>
    /// <returns>The text of the <c>Version</c> element.</returns>
    private static string Version()
    {
        const string open = "<Version>";
        const string close = "</Version>";
        string props = File.ReadAllText(RepositoryFiles.PathOf("Directory.Build.props"));
        int start = props.IndexOf(open, StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0, customMessage: "Directory.Build.props has a Version element");
        int end = props.IndexOf(close, start, StringComparison.Ordinal);
        end.ShouldBeGreaterThan(start, customMessage: "the Version element is closed");
        return props[(start + open.Length)..end];
    }

    /// <summary>
    /// Reads the section of the version of the build: its heading line and the lines below it, up to the next second-level heading.
    /// </summary>
    /// <returns>The heading and the body.</returns>
    private static (string Heading, string Body) Release()
    {
        string[] lines = File.ReadAllLines(RepositoryFiles.PathOf("CHANGELOG.md"));
        string prefix = "## [" + Version() + "]";
        int start = Array.FindIndex(lines, line => line.StartsWith(prefix, StringComparison.Ordinal));
        start.ShouldBeGreaterThanOrEqualTo(0, customMessage: $"the changelog has a section for {Version()}");
        int next = Array.FindIndex(lines, start + 1, line => line.StartsWith("## ", StringComparison.Ordinal));
        int end = next < 0 ? lines.Length : next;
        return (lines[start], string.Join('\n', lines[(start + 1)..end]));
    }
}

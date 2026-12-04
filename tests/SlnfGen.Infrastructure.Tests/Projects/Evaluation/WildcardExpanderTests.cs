using Shouldly;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the wildcard expansion on disk: names compared without case, ** over folders, Exclude, the match cap, and the
/// cache that expands each pattern once per run.
/// </summary>
public sealed class WildcardExpanderTests : IDisposable
{
    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void Expand_StarMatchesNamesIgnoringCase()
    {
        folder.WriteText("Libs/Y.csproj", string.Empty);
        folder.WriteText("Libs/x.txt", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 10).Expand(Full("Libs/*.CSPROJ"), []);

        matches.Files.ShouldBeSamePathsAs([Full("Libs/Y.csproj")]);
    }

    [Fact]
    public void Expand_DoubleStarMatchesZeroOrMoreFolders_InOrdinalOrder()
    {
        folder.WriteText("Libs/A.csproj", string.Empty);
        folder.WriteText("Libs/one/B.csproj", string.Empty);
        folder.WriteText("Libs/one/two/C.csproj", string.Empty);
        folder.WriteText("Libs/one/readme.md", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 10).Expand(Full("Libs/**/*.csproj"), []);

        matches.Files.ShouldBeSamePathsAs([Full("Libs/A.csproj"), Full("Libs/one/B.csproj"), Full("Libs/one/two/C.csproj")]);
    }

    [Fact]
    public void Expand_ExcludeRemovesLiteralAndPatternMatches()
    {
        folder.WriteText("Libs/A.csproj", string.Empty);
        folder.WriteText("Libs/Skip/S.csproj", string.Empty);
        folder.WriteText("Libs/samples/Demo.csproj", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 10).Expand(
            Full("Libs/**/*.csproj"),
            [Full("Libs/Skip/S.csproj"), Full("Libs/**/samples/**")]);

        matches.Files.ShouldBeSamePathsAs([Full("Libs/A.csproj")]);
    }

    [Fact]
    public void Expand_QuestionMarkInAFolderName_MatchesOneCharacterOfThatName()
    {
        folder.WriteText("Lib1/x.csproj", string.Empty);
        folder.WriteText("Lib12/x.csproj", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 10).Expand(Full("Lib?/*.csproj"), []);

        matches.Files.ShouldBeSamePathsAs([Full("Lib1/x.csproj")]);
    }

    [Fact]
    public void Expand_MoreMatchesThanTheCap_IsCappedWithNoFiles()
    {
        folder.WriteText("a.csproj", string.Empty);
        folder.WriteText("b.csproj", string.Empty);
        folder.WriteText("c.csproj", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 2).Expand(Full("*.csproj"), []);

        matches.Capped.ShouldBeTrue();
        matches.Files.ShouldBeEmpty();
    }

    [Fact]
    public void Expand_ExactlyTheCap_IsNotCapped()
    {
        folder.WriteText("a.csproj", string.Empty);
        folder.WriteText("b.csproj", string.Empty);
        folder.WriteText("c.csproj", string.Empty);

        WildcardMatches matches = new WildcardExpander(maxMatches: 3).Expand(Full("*.csproj"), []);

        matches.Capped.ShouldBeFalse();
        matches.Files.Count.ShouldBe(3);
    }

    [Fact]
    public void Cache_ExpandsEachPatternAndExcludeSetOnce()
    {
        folder.WriteText("Libs/A.csproj", string.Empty);
        WildcardCache cache = new(maxMatches: 10);
        var allowance = new WalkAllowance(cache.Budget);
        WildcardMatches first = cache.Get(Full("Libs/*.csproj"), [], allowance);
        folder.WriteText("Libs/B.csproj", string.Empty);

        WildcardMatches second = cache.Get(Full("Libs/*.csproj"), [], allowance);
        WildcardMatches withExclude = cache.Get(Full("Libs/*.csproj"), [Full("Libs/A.csproj")], allowance);

        ReferenceEquals(first, second).ShouldBeTrue();
        second.Files.ShouldBeSamePathsAs([Full("Libs/A.csproj")]);
        withExclude.Files.ShouldBeSamePathsAs([Full("Libs/B.csproj")]);
    }

    [Theory]
    [InlineData("*.csproj", "A.CSPROJ", true)]
    [InlineData("a?c", "ABC", true)]
    [InlineData("a?c", "ac", false)]
    [InlineData("*", "", true)]
    [InlineData("a*b*c", "axxbyyc", true)]
    [InlineData("a*b*c", "axxbyy", false)]
    public void NameMatches_FollowsTheMSBuildWildcards(string pattern, string name, bool expected)
    {
        GlobPattern.NameMatches(pattern, name).ShouldBe(expected);
    }

    [Fact]
    public void Matches_DoubleStarMatchesNoFolderAndManyFolders()
    {
        GlobPattern.Matches("/r/**/x.csproj", "/r/x.csproj").ShouldBeTrue();
        GlobPattern.Matches("/r/**/x.csproj", "/r/a/b/x.csproj").ShouldBeTrue();
        GlobPattern.Matches("/r/*/x.csproj", "/r/a/b/x.csproj").ShouldBeFalse();
    }

    private string Full(string relative)
    {
        return ProjectPath.From(folder.FullPath).Combine(relative).Value;
    }
}

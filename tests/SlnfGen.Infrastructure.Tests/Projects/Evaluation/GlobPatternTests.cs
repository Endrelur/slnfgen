using Shouldly;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the matcher of MSBuild file patterns: names without case, <c>*</c> and <c>?</c> inside a name, and <c>**</c> over
/// folders. A pattern with many <c>**</c> segments must still finish quickly against a deep tree.
/// </summary>
public sealed class GlobPatternTests
{
    private const int HostileDoubleStars = 14;
    private const int DeepFolders = 25;
    private const int FinishBoundSeconds = 5;

    [Theory]
    [InlineData("**/*.csproj", "src/A/A.csproj", true)]
    [InlineData("**/*.csproj", "A.csproj", true)]
    [InlineData("src/**/B.csproj", "src/x/y/B.csproj", true)]
    [InlineData("src/**/B.csproj", "src/B.csproj", true)]
    [InlineData("src/**/B.csproj", "other/B.csproj", false)]
    [InlineData("**/a/**/b/*.txt", "x/a/y/b/c.txt", true)]
    [InlineData("**/a/**/b/*.txt", "x/a/y/c.txt", false)]
    [InlineData("*/?.csproj", "src/A.csproj", true)]
    [InlineData("*/?.csproj", "src/AB.csproj", false)]
    [InlineData("**/*.CSPROJ", "src/a.csproj", true)]
    public void Matches_NormalPatterns_KeepTheirMeaning(string pattern, string path, bool expected)
    {
        GlobPattern.Matches(pattern, path).ShouldBe(expected);
    }

    [Fact]
    public async Task Matches_HostilePattern_FinishesWithinTheBoundAgainstADeepTree()
    {
        string pattern = string.Join('/', Enumerable.Repeat("**", HostileDoubleStars)) + "/*.zzz";
        string path = string.Join('/', Enumerable.Range(0, DeepFolders).Select(index => $"d{index}")) + "/f.txt";

        bool matched = false;

        bool finished = await WithinBound.FinishesAsync(() => matched = GlobPattern.Matches(pattern, path), FinishBoundSeconds);

        finished.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched.ShouldBeFalse();
    }

    [Fact]
    public async Task Matches_HostilePatternThatMatches_FindsTheFileWithinTheBound()
    {
        string pattern = string.Join('/', Enumerable.Repeat("**", HostileDoubleStars)) + "/*.zzz";
        string path = string.Join('/', Enumerable.Range(0, DeepFolders).Select(index => $"d{index}")) + "/f.zzz";

        bool matched = false;

        bool finished = await WithinBound.FinishesAsync(() => matched = GlobPattern.Matches(pattern, path), FinishBoundSeconds);

        finished.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched.ShouldBeTrue();
    }
}

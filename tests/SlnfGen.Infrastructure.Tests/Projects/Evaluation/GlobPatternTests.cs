using Shouldly;
using SlnfGen.Infrastructure.Projects.Evaluation;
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

        bool? matched = await ResultWithin(() => GlobPattern.Matches(pattern, path));

        matched.HasValue.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched!.Value.ShouldBeFalse();
    }

    [Fact]
    public async Task Matches_HostilePatternThatMatches_FindsTheFileWithinTheBound()
    {
        string pattern = string.Join('/', Enumerable.Repeat("**", HostileDoubleStars)) + "/*.zzz";
        string path = string.Join('/', Enumerable.Range(0, DeepFolders).Select(index => $"d{index}")) + "/f.zzz";

        bool? matched = await ResultWithin(() => GlobPattern.Matches(pattern, path));

        matched.HasValue.ShouldBeTrue($"the match did not finish within {FinishBoundSeconds} seconds");
        matched!.Value.ShouldBeTrue();
    }

    /// <summary>
    /// Runs a match on a worker and waits for it for a bounded time. The result is null when the bound passes first, so a
    /// match that never ends fails the test instead of hanging the run.
    /// </summary>
    /// <param name="work">The match to run.</param>
    /// <returns>The result of the match, or null when it did not finish within the bound.</returns>
    private static async Task<bool?> ResultWithin(Func<bool> work)
    {
        try
        {
            return await Task.Run(work, TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(FinishBoundSeconds), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }
}

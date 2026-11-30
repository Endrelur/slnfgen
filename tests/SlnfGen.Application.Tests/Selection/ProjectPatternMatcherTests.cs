using Shouldly;
using SlnfGen.Application.Selection;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Selection;

public sealed class ProjectPatternMatcherTests
{
    [Fact]
    public void Matches_NamePatternEqualToProjectName_ReturnsTrue()
    {
        ProjectPatternMatcher matcher = new("Api");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_NamePatternDifferingInCase_ReturnsTrue()
    {
        ProjectPatternMatcher matcher = new("api");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_NamePatternThatIsOnlyPartOfName_ReturnsFalse()
    {
        ProjectPatternMatcher matcher = new("Api");

        matcher.Matches(ProjectPath.From("src/Api.Tests/Api.Tests.csproj")).ShouldBeFalse();
    }

    [Fact]
    public void Matches_NamePatternOnProjectsWithSameNameInDifferentFolders_ReturnsTrueForEach()
    {
        ProjectPatternMatcher matcher = new("Common");

        matcher.Matches(ProjectPath.From("src/Common/Common.csproj")).ShouldBeTrue();
        matcher.Matches(ProjectPath.From("lib/Common/Common.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_PathPatternEqualToProjectPath_ReturnsTrue()
    {
        ProjectPatternMatcher matcher = new("src/Api/Api.csproj");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_PathPatternOfOtherProject_ReturnsFalse()
    {
        ProjectPatternMatcher matcher = new("src/Api/Api.csproj");

        matcher.Matches(ProjectPath.From("lib/Api/Api.csproj")).ShouldBeFalse();
    }

    [Fact]
    public void Matches_PathPatternDifferingInCase_ReturnsTrue()
    {
        ProjectPatternMatcher matcher = new("SRC/api/API.csproj");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_PathPatternWithBackslashes_MatchesLikeForwardSlashes()
    {
        ProjectPatternMatcher matcher = new(@"src\Api\Api.csproj");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_DoubleStarGlobOnFolderNameWithoutExtension_MatchesProjectsInTestFolders()
    {
        ProjectPatternMatcher matcher = new("**/*.Tests");

        matcher.Matches(ProjectPath.From("src/Api.Tests/Api.Tests.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_DoubleStarGlobOnProjectWithoutTestSuffix_ReturnsFalse()
    {
        ProjectPatternMatcher matcher = new("**/*.Tests");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeFalse();
    }

    [Fact]
    public void Matches_GlobWithExtension_MatchesProjectFileUnderFolder()
    {
        ProjectPatternMatcher matcher = new("src/**/*.csproj");

        matcher.Matches(ProjectPath.From("src/Api/Deep/Api.csproj")).ShouldBeTrue();
    }

    [Fact]
    public void Matches_GlobWithExtensionOutsideFolder_ReturnsFalse()
    {
        ProjectPatternMatcher matcher = new("src/**/*.csproj");

        matcher.Matches(ProjectPath.From("lib/Api/Api.csproj")).ShouldBeFalse();
    }

    [Fact]
    public void Matches_SingleStarGlob_DoesNotCrossFolders()
    {
        ProjectPatternMatcher matcher = new("src/*.csproj");

        matcher.Matches(ProjectPath.From("src/Api/Api.csproj")).ShouldBeFalse();
    }

    [Fact]
    public void Matches_DoubleStarGlobAtRoot_MatchesProjectInSolutionFolder()
    {
        ProjectPatternMatcher matcher = new("**/Api.csproj");

        matcher.Matches(ProjectPath.From("Api.csproj")).ShouldBeTrue();
    }
}

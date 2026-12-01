using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks which property values are paths and how each one is turned into the text that the reference reader substitutes.
/// </summary>
public sealed class PropertyValueResolverTests
{
    private static readonly ProjectPath ConfigDirectory = ProjectPath.From("/repo/config");

    [Theory]
    [InlineData(".", "/repo/config/")]
    [InlineData("./", "/repo/config/")]
    [InlineData("..", "/repo/")]
    [InlineData("../", "/repo/")]
    [InlineData("../shared", "/repo/shared/")]
    [InlineData("../shared/", "/repo/shared/")]
    [InlineData("src/", "/repo/config/src/")]
    [InlineData("src/./lib/../core", "/repo/config/src/core/")]
    public void ValueOf_RelativePathWithForwardSlashes_IsResolvedAgainstTheConfigFolder(string value, string expected)
    {
        PropertyValueResolver.ValueOf(ConfigDirectory, value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("..\\", "/repo/")]
    [InlineData("..\\shared\\", "/repo/shared/")]
    [InlineData(".\\", "/repo/config/")]
    [InlineData("src\\", "/repo/config/src/")]
    public void ValueOf_RelativePathWithBackslashes_IsResolvedAgainstTheConfigFolder(string value, string expected)
    {
        PropertyValueResolver.ValueOf(ConfigDirectory, value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("/abs/root", "/abs/root/")]
    [InlineData("/abs/root/", "/abs/root/")]
    [InlineData("\\abs\\root", "/abs/root/")]
    [InlineData("C:\\Repo", "C:/Repo/")]
    [InlineData("C:/Repo/", "C:/Repo/")]
    public void ValueOf_AbsolutePath_KeepsItsLocationAndGainsATrailingSeparator(string value, string expected)
    {
        PropertyValueResolver.ValueOf(ConfigDirectory, value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("Release")]
    [InlineData("src")]
    [InlineData("Debug+AnyCPU")]
    [InlineData("")]
    public void ValueOf_TextWithoutASeparatorOrDot_IsPassedVerbatim(string value)
    {
        PropertyValueResolver.ValueOf(ConfigDirectory, value).ShouldBe(value);
    }

    [Theory]
    [InlineData(".", true)]
    [InlineData("..", true)]
    [InlineData("./x", true)]
    [InlineData("\\x", true)]
    [InlineData("C:\\x", true)]
    [InlineData("a/b", true)]
    [InlineData("a\\b", true)]
    [InlineData("Release", false)]
    [InlineData("src", false)]
    public void IsPathLike_FollowsTheRule(string value, bool expected)
    {
        PropertyValueResolver.IsPathLike(value).ShouldBe(expected);
    }

    [Theory]
    [InlineData("C:", true)]
    [InlineData("C:lib", true)]
    [InlineData("c:\\x", true)]
    [InlineData("1:x", false)]
    [InlineData(":x", false)]
    public void IsPathLike_DriveLetterRule_NeedsAnAsciiLetterBeforeTheColon(string value, bool expected)
    {
        PropertyValueResolver.IsPathLike(value).ShouldBe(expected);
    }
}

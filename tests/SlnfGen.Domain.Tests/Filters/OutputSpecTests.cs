using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Filters;

public sealed class OutputSpecTests
{
    private static readonly ProjectPath ConfigFolder = ProjectPath.From("/repo/config");

    [Fact]
    public void FileNameFor_NoFileName_FollowsTheFilterName()
    {
        new OutputSpec(Directory: null, FileName: null).FileNameFor("backend").ShouldBe("backend.slnf");
    }

    [Fact]
    public void PathIn_NoDirectory_IsTheFileInTheConfigFolder()
    {
        ProjectPath path = new OutputSpec(Directory: null, FileName: null).PathIn(ConfigFolder, "backend");

        path.Value.ShouldBe("/repo/config/backend.slnf");
    }

    [Fact]
    public void PathIn_BackslashDotDotFolder_IsTheSamePathAsTheConfigFolder()
    {
        // A backslash separates folder segments, so 'sub\..' is the configuration folder itself.
        ProjectPath viaBackslash = new OutputSpec(Directory: "sub\\..", FileName: "same.slnf").PathIn(ConfigFolder, "alpha");
        ProjectPath plain = new OutputSpec(Directory: null, FileName: "same.slnf").PathIn(ConfigFolder, "beta");

        viaBackslash.ShouldBe(plain);
    }
}

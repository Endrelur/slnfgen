using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Filters;

/// <summary>
/// Checks that the filter store reads a filter file in either slash style and fails with the right code when the file
/// is missing or does not have the expected shape.
/// </summary>
public sealed class SlnfFileStoreReadTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Read_BackslashPaths_ReturnsForwardSlashPaths()
    {
        string slnfPath = directory.WriteText("backend.slnf", """
            {
              "solution": {
                "path": "..\\src\\MyApp.slnx",
                "projects": [ "src\\Api\\Api.csproj", "src\\Core\\Core.csproj" ]
              }
            }
            """);

        SolutionFilter filter = ResultAssertions.ValueOf(new SlnfFileStore().Read(slnfPath));

        filter.SolutionPath.ShouldBe("../src/MyApp.slnx");
        filter.Projects.Select(project => project.Value).ShouldBe(["src/Api/Api.csproj", "src/Core/Core.csproj"]);
    }

    [Fact]
    public void Read_ForwardSlashPaths_ReturnsTheSameFilter()
    {
        string slnfPath = directory.WriteText("backend.slnf", """
            { "solution": { "path": "../src/MyApp.slnx", "projects": [ "src/Api/Api.csproj" ] } }
            """);

        SolutionFilter filter = ResultAssertions.ValueOf(new SlnfFileStore().Read(slnfPath));

        filter.SolutionPath.ShouldBe("../src/MyApp.slnx");
        filter.Projects.Select(project => project.Value).ShouldBe(["src/Api/Api.csproj"]);
    }

    [Fact]
    public void Read_WrittenFile_RoundTripsTheFilter()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        var written = SolutionFilter.Create(
            "../src/MyApp.slnx",
            [ProjectPath.From("src/Core/Core.csproj"), ProjectPath.From("src/Api/Api.csproj")]);
        ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, written));

        SolutionFilter read = ResultAssertions.ValueOf(new SlnfFileStore().Read(slnfPath));

        read.SolutionPath.ShouldBe(written.SolutionPath);
        read.Projects.ShouldBe(written.Projects.ToArray());
    }

    [Fact]
    public void Read_EmptyProjectList_ReturnsNoProjects()
    {
        string slnfPath = directory.WriteText("backend.slnf", """
            { "solution": { "path": "App.slnx", "projects": [] } }
            """);

        SolutionFilter filter = ResultAssertions.ValueOf(new SlnfFileStore().Read(slnfPath));

        filter.Projects.ShouldBeEmpty();
    }

    [Fact]
    public void Read_MissingFile_FailsWithFilterNotFound()
    {
        string slnfPath = directory.PathOf("missing.slnf");

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Read(slnfPath));

        error.Code.ShouldBe(ErrorCode.FilterNotFound);
        error.Path.ShouldBe(slnfPath);
    }

    [Fact]
    public void Read_InvalidJson_FailsWithFilterUnreadable()
    {
        string slnfPath = directory.WriteText("backend.slnf", "{ \"solution\": ");

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Read(slnfPath));

        error.Code.ShouldBe(ErrorCode.FilterUnreadable);
        error.Path.ShouldBe(slnfPath);
    }

    [Theory]
    [InlineData("{ \"projects\": [] }")]
    [InlineData("{ \"solution\": { \"projects\": [] } }")]
    [InlineData("{ \"solution\": { \"path\": \"App.slnx\" } }")]
    [InlineData("{ \"solution\": { \"path\": \"App.slnx\", \"projects\": [ 3 ] } }")]
    [InlineData("[]")]
    [InlineData("null")]
    public void Read_WrongShape_FailsWithFilterUnreadable(string json)
    {
        string slnfPath = directory.WriteText("backend.slnf", json);

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Read(slnfPath));

        error.Code.ShouldBe(ErrorCode.FilterUnreadable);
    }
}

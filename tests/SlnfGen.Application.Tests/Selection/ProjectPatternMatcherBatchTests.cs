using Shouldly;
using SlnfGen.Application.Selection;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Application.Tests.Selection;

/// <summary>
/// Checks that the batch match, which the selection uses for every project of a graph at once, selects exactly the projects
/// that the per-project match selects.
/// </summary>
public sealed class ProjectPatternMatcherBatchTests
{
    private static readonly string[] ProjectPaths =
    [
        "src/App/App.csproj",
        "src/App.Tests/App.Tests.csproj",
        "test/Unit/Unit.csproj",
        "lib/Shared/Shared.csproj",
        "src/Testing/Support.csproj",
        "Root.csproj",
        "src/Api/Api.csproj",
    ];

    [Theory]
    [InlineData("**/*Test*/**")]
    [InlineData("**/test/**")]
    [InlineData("src/**")]
    [InlineData("**/Api.csproj")]
    [InlineData("src\\*\\Api.csproj")]
    [InlineData("Api")]
    public void MatchAll_AnyPattern_SelectsTheSameProjectsAsMatchesPerProject(string pattern)
    {
        ProjectGraph graph = GraphOf(ProjectPaths);
        var matcher = new ProjectPatternMatcher(pattern);

        ProjectSet selected = matcher.MatchAll(graph);

        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            selected.Contains(projectId).ShouldBe(matcher.Matches(graph.PathOf(projectId)), graph.PathOf(projectId).Value);
        }
    }

    [Fact]
    public void MatchAll_GlobWithNoMatches_SelectsNothing()
    {
        ProjectGraph graph = GraphOf(ProjectPaths);

        ProjectSet selected = new ProjectPatternMatcher("**/Missing*/**").MatchAll(graph);

        selected.IsEmpty.ShouldBeTrue();
    }

    private static ProjectGraph GraphOf(string[] paths)
    {
        var builder = new ProjectGraphBuilder();
        foreach (string path in paths)
        {
            Result<int> added = builder.AddProject(ProjectPath.From(path));
            added.IsSuccess.ShouldBeTrue();
        }

        return builder.Build();
    }
}

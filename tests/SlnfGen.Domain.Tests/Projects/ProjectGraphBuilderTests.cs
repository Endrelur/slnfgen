using Shouldly;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

public sealed class ProjectGraphBuilderTests
{
    [Fact]
    public void AddProject_NewPaths_ReturnSequentialIds()
    {
        ProjectGraphBuilder builder = new();

        builder.AddProject(ProjectPath.From("a/A.csproj")).TryGetValue(out int first).ShouldBeTrue();
        builder.AddProject(ProjectPath.From("b/B.csproj")).TryGetValue(out int second).ShouldBeTrue();

        first.ShouldBe(0);
        second.ShouldBe(1);
    }

    [Fact]
    public void AddProject_SamePathIgnoringCase_ReturnsInvalidArgument()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("src/App.csproj")).IsSuccess.ShouldBeTrue();

        Result<int> duplicate = builder.AddProject(ProjectPath.From("SRC/app.csproj"));

        duplicate.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.InvalidArgument);
        error.Message.ShouldContain("added twice");
    }

    [Fact]
    public void AddProject_SameFileNameInDifferentFolders_AreDifferentProjects()
    {
        ProjectGraphBuilder builder = new();

        Result<int> first = builder.AddProject(ProjectPath.From("src/Core/Core.csproj"));
        Result<int> second = builder.AddProject(ProjectPath.From("tests/Core/Core.csproj"));

        first.IsSuccess.ShouldBeTrue();
        second.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void AddDependency_UnknownSourceId_ReturnsFailure()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("a/A.csproj")).IsSuccess.ShouldBeTrue();

        Result result = builder.AddDependency(source: 5, target: 0);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void AddDependency_UnknownTargetId_ReturnsFailure()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("a/A.csproj")).IsSuccess.ShouldBeTrue();

        Result result = builder.AddDependency(source: 0, target: 1);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public void AddDependency_NegativeId_ReturnsInvalidArgument()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("a/A.csproj")).IsSuccess.ShouldBeTrue();

        Result result = builder.AddDependency(source: -1, target: 0);

        result.TryGetError(out Error error).ShouldBeTrue();
        error.Code.ShouldBe(ErrorCode.InvalidArgument);
    }

    [Fact]
    public void Build_DuplicateEdges_AreCollapsed()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("a/A.csproj")).IsSuccess.ShouldBeTrue();
        builder.AddProject(ProjectPath.From("b/B.csproj")).IsSuccess.ShouldBeTrue();
        builder.AddDependency(source: 0, target: 1).IsSuccess.ShouldBeTrue();
        builder.AddDependency(source: 0, target: 1).IsSuccess.ShouldBeTrue();

        ProjectGraph graph = builder.Build();

        graph.DependenciesOf(0).ToArray().ShouldBe([1]);
    }

    [Fact]
    public void Build_DependenciesAddedInAnyOrder_AreListedByAscendingTargetId()
    {
        ProjectGraph graph = GraphFixture.Create(4, (0, 3), (0, 1), (0, 2));

        graph.DependenciesOf(0).ToArray().ShouldBe([1, 2, 3]);
    }

    [Fact]
    public void Build_EmptyBuilder_HasNoProjects()
    {
        ProjectGraph graph = new ProjectGraphBuilder().Build();

        graph.Count.ShouldBe(0);
    }

    [Fact]
    public void Build_ProjectsAddedAfterBuild_DoNotChangeBuiltGraph()
    {
        ProjectGraphBuilder builder = new();
        builder.AddProject(ProjectPath.From("a/A.csproj")).IsSuccess.ShouldBeTrue();
        ProjectGraph graph = builder.Build();

        builder.AddProject(ProjectPath.From("b/B.csproj")).IsSuccess.ShouldBeTrue();

        graph.Count.ShouldBe(1);
    }

    [Fact]
    public void Build_ProjectWithoutEdges_HasNoDependencies()
    {
        ProjectGraph graph = GraphFixture.Create(2);

        graph.DependenciesOf(0).IsEmpty.ShouldBeTrue();
    }
}

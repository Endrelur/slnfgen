using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Filters;

public sealed class SolutionFilterTests
{
    [Fact]
    public void Create_UnsortedProjects_SortsOrdinalIgnoreCase()
    {
        ProjectPath[] projects =
        [
            ProjectPath.From("src/b.csproj"),
            ProjectPath.From("src/A.csproj"),
            ProjectPath.From("lib/c.csproj"),
        ];

        var filter = SolutionFilter.Create(solutionPath: "../src/App.slnx", projects: projects);

        filter.Projects.Select(project => project.Value).ShouldBe(["lib/c.csproj", "src/A.csproj", "src/b.csproj"]);
    }

    [Fact]
    public void Create_DuplicateProjects_AreRemoved()
    {
        ProjectPath[] projects =
        [
            ProjectPath.From("src/App.csproj"),
            ProjectPath.From("src/App.csproj"),
            ProjectPath.From(@"src\App.csproj"),
        ];

        var filter = SolutionFilter.Create(solutionPath: "../src/App.slnx", projects: projects);

        filter.Projects.Count.ShouldBe(1);
    }

    [Fact]
    public void Create_SameProjectWithDifferentCase_IsDeduplicated()
    {
        ProjectPath[] projects =
        [
            ProjectPath.From("src/App.csproj"),
            ProjectPath.From("SRC/app.csproj"),
        ];

        var filter = SolutionFilter.Create(solutionPath: "../src/App.slnx", projects: projects);

        filter.Projects.Count.ShouldBe(1);
    }

    [Fact]
    public void Create_SameProjectWithDifferentCase_PicksSameSpellingForAnyInputOrder()
    {
        var lower = ProjectPath.From("src/app.csproj");
        var upper = ProjectPath.From("SRC/App.csproj");

        var fromLowerFirst = SolutionFilter.Create(
            solutionPath: "../src/App.slnx",
            projects: [lower, upper]);
        var fromUpperFirst = SolutionFilter.Create(
            solutionPath: "../src/App.slnx",
            projects: [upper, lower]);

        fromLowerFirst.Projects[0].Value.ShouldBe(fromUpperFirst.Projects[0].Value);
    }

    [Fact]
    public void Create_NoProjects_HasEmptyProjectList()
    {
        var filter = SolutionFilter.Create(solutionPath: "../src/App.slnx", projects: []);

        filter.Projects.ShouldBeEmpty();
    }

    [Fact]
    public void Create_KeepsSolutionPath()
    {
        var filter = SolutionFilter.Create(solutionPath: "../src/App.slnx", projects: []);

        filter.SolutionPath.ShouldBe("../src/App.slnx");
    }
}

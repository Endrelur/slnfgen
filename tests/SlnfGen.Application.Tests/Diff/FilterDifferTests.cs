using Shouldly;
using SlnfGen.Application.Diff;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Diff;

public sealed class FilterDifferTests
{
    private const string SolutionPath = "../src/App.slnx";
    private const string AppPath = "src/App/App.csproj";
    private const string LibPath = "src/Lib/Lib.csproj";
    private const string CorePath = "src/Core/Core.csproj";

    private readonly FilterDiffer differ = new();

    [Fact]
    public void Diff_NoExistingFile_ReportsNewWithEveryProjectAdded()
    {
        SolutionFilter generated = Filter(SolutionPath, LibPath, AppPath);

        FilterDiff diff = differ.Diff(existing: null, generated: generated);

        diff.Kind.ShouldBe(FilterChangeKind.New);
        Paths(diff.Added).ShouldBe([AppPath, LibPath]);
        diff.Removed.ShouldBeEmpty();
        diff.SolutionPathChanged.ShouldBeFalse();
    }

    [Fact]
    public void Diff_SameProjectsAndSolutionPath_ReportsUnchanged()
    {
        SolutionFilter existing = Filter(SolutionPath, AppPath, LibPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath, LibPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
        diff.Added.ShouldBeEmpty();
        diff.Removed.ShouldBeEmpty();
        diff.SolutionPathChanged.ShouldBeFalse();
    }

    [Fact]
    public void Diff_ProjectAddedAndProjectRemoved_ReportsChangedWithBothLists()
    {
        SolutionFilter existing = Filter(SolutionPath, AppPath, LibPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath, CorePath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Changed);
        Paths(diff.Added).ShouldBe([CorePath]);
        Paths(diff.Removed).ShouldBe([LibPath]);
    }

    [Fact]
    public void Diff_OnlyProjectRemoved_ReportsChangedWithRemovedList()
    {
        SolutionFilter existing = Filter(SolutionPath, AppPath, LibPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Changed);
        diff.Added.ShouldBeEmpty();
        Paths(diff.Removed).ShouldBe([LibPath]);
    }

    [Fact]
    public void Diff_OnlySolutionPathChanged_ReportsChangedWithFlag()
    {
        SolutionFilter existing = Filter("../old/App.slnx", AppPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Changed);
        diff.Added.ShouldBeEmpty();
        diff.Removed.ShouldBeEmpty();
        diff.SolutionPathChanged.ShouldBeTrue();
    }

    [Fact]
    public void Diff_SameProjectsInDifferentOrder_ReportsUnchanged()
    {
        SolutionFilter existing = Filter(SolutionPath, LibPath, AppPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath, LibPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
    }

    [Fact]
    public void Diff_ProjectPathDifferingOnlyInCase_ReportsUnchanged()
    {
        SolutionFilter existing = Filter(SolutionPath, "SRC/app/APP.csproj");
        SolutionFilter generated = Filter(SolutionPath, AppPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
    }

    [Fact]
    public void Diff_SolutionPathWithBackslashes_ReportsUnchanged()
    {
        SolutionFilter existing = Filter(@"..\src\App.slnx", AppPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
        diff.SolutionPathChanged.ShouldBeFalse();
    }

    [Fact]
    public void Diff_SolutionPathDifferingOnlyInCase_ReportsUnchanged()
    {
        SolutionFilter existing = Filter("../SRC/App.slnx", AppPath);
        SolutionFilter generated = Filter(SolutionPath, AppPath);

        FilterDiff diff = differ.Diff(existing, generated);

        diff.Kind.ShouldBe(FilterChangeKind.Unchanged);
    }

    [Fact]
    public void Diff_NewFileWithUnsortedProjects_ListsAddedInOrdinalIgnoreCaseOrder()
    {
        SolutionFilter generated = Filter(
            SolutionPath,
            "src/zeta/Zeta.csproj",
            "src/Alpha/Alpha.csproj",
            "src/beta/Beta.csproj");

        FilterDiff diff = differ.Diff(existing: null, generated: generated);

        Paths(diff.Added).ShouldBe(["src/Alpha/Alpha.csproj", "src/beta/Beta.csproj", "src/zeta/Zeta.csproj"]);
    }

    [Fact]
    public void Diff_RemovedProjectsOutOfOrder_ListsRemovedInOrdinalIgnoreCaseOrder()
    {
        SolutionFilter existing = Filter(SolutionPath, "src/zeta/Zeta.csproj", "src/Alpha/Alpha.csproj");
        SolutionFilter generated = Filter(SolutionPath);

        FilterDiff diff = differ.Diff(existing, generated);

        Paths(diff.Removed).ShouldBe(["src/Alpha/Alpha.csproj", "src/zeta/Zeta.csproj"]);
    }

    private static SolutionFilter Filter(string solutionPath, params string[] projectPaths)
    {
        IReadOnlyList<ProjectPath> projects = projectPaths.Select(ProjectPath.From).ToList();
        return new SolutionFilter(SolutionPath: solutionPath, Projects: projects);
    }

    private static string[] Paths(IEnumerable<ProjectPath> projects)
    {
        return projects.Select(project => project.Value).ToArray();
    }
}

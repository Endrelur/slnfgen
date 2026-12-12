using Shouldly;
using SlnfGen.Application.Selection;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Selection;

public sealed class SelectionResolverTests
{
    private const string AppPath = "src/App/App.csproj";
    private const string LibPath = "src/Lib/Lib.csproj";
    private const string CorePath = "src/Core/Core.csproj";
    private const string OtherPath = "lib/Other/Other.csproj";

    private readonly SelectionResolver resolver = new();

    [Fact]
    public void Resolve_IncludeWithoutDependencies_SelectsOnlyMatchedProject()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .Build();

        SelectionResult selection = Resolve(FilterSpecBuilder.Named("App").Include("App").Build(), graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath]);
    }

    [Fact]
    public void Resolve_IncludeWithDependenciesOnChain_SelectsWholeChain()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject(CorePath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, CorePath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App", withDependencies: true).Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath, CorePath, LibPath]);
    }

    [Fact]
    public void Resolve_IncludeWithDependenciesOnDiamond_SelectsSharedDependencyOnce()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject("src/Top/Top.csproj")
            .WithProject("src/Left/Left.csproj")
            .WithProject("src/Right/Right.csproj")
            .WithProject(CorePath)
            .WithReference("src/Top/Top.csproj", "src/Left/Left.csproj")
            .WithReference("src/Top/Top.csproj", "src/Right/Right.csproj")
            .WithReference("src/Left/Left.csproj", CorePath)
            .WithReference("src/Right/Right.csproj", CorePath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Top").Include("Top", withDependencies: true).Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects)
            .ShouldBe([CorePath, "src/Left/Left.csproj", "src/Right/Right.csproj", "src/Top/Top.csproj"]);
    }

    [Fact]
    public void Resolve_ExcludedProjectReferencedByResult_RemovesItAndWarns()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Exclude("Lib").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath]);
        Finding warning = ResultAssertions.WithId(selection.Findings, "SEL002").Single();
        warning.Severity.ShouldBe(Severity.Warning);
        warning.Message.ShouldContain(AppPath);
        warning.Message.ShouldContain(LibPath);
        warning.Hint.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Resolve_ExcludeWithDependencies_RemovesExcludedProjectAndItsClosure()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject(CorePath)
            .WithReference(LibPath, CorePath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Exclude("Lib", withDependencies: true).Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath]);
        selection.Findings.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_NoIncludeAndGlobExclude_SelectsEveryProjectExceptMatches()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject("tests/App.Tests/App.Tests.csproj")
            .WithProject("tests/Lib.Tests/Lib.Tests.csproj")
            .WithReference(AppPath, LibPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Exclude("**/*.Tests").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath, LibPath]);
        selection.Findings.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_IncludeAndExcludeOfSameProject_ExcludeWins()
    {
        ProjectGraph graph = new ProjectGraphFixture().WithProject(AppPath).WithProject(LibPath).Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").Exclude("App").Build();

        SelectionResult selection = Resolve(filter, graph);

        selection.Projects.IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Resolve_CycleBetweenSelectedProjects_TerminatesAndReportsCycle()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Loop").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath, LibPath]);
        Finding cycle = ResultAssertions.WithId(selection.Findings, "SEL003").Single();
        cycle.Severity.ShouldBe(Severity.Warning);
        cycle.Message.ShouldContain(AppPath);
        cycle.Message.ShouldContain(LibPath);
    }

    [Fact]
    public void Resolve_CycleFound_MessageNamesTheFilter()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Loop").Build();

        Finding cycle = ResultAssertions.WithId(Resolve(filter, graph).Findings, "SEL003").Single();

        cycle.Message.ShouldContain("Filter 'Loop'");
    }

    [Fact]
    public void Resolve_SameCycleInTwoFilters_MessagesNameTheirOwnFilter()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .Build();

        Finding first = ResultAssertions.WithId(Resolve(FilterSpecBuilder.Named("First").Build(), graph).Findings, "SEL003").Single();
        Finding second = ResultAssertions.WithId(Resolve(FilterSpecBuilder.Named("Second").Build(), graph).Findings, "SEL003").Single();

        first.Message.ShouldContain("'First'");
        first.Message.ShouldNotContain("'Second'");
        second.Message.ShouldContain("'Second'");
        second.Message.ShouldNotContain("'First'");
    }

    [Fact]
    public void Resolve_CycleWithExcludedMember_IsNotReportedAsCycle()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Loop").Exclude("Lib").Build();

        SelectionResult selection = Resolve(filter, graph);

        ResultAssertions.WithId(selection.Findings, "SEL003").ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_CycleThatExistsOnlyAfterExclusion_IsReported()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject(CorePath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .WithReference(LibPath, CorePath)
            .WithReference(AppPath, CorePath)
            .WithReference(CorePath, AppPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Loop").Exclude("Lib").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath, CorePath]);
        Finding cycle = ResultAssertions.WithId(selection.Findings, "SEL003").Single();
        cycle.Message.ShouldContain(AppPath);
        cycle.Message.ShouldContain(CorePath);
        cycle.Message.ShouldNotContain(LibPath);
    }

    [Fact]
    public void Resolve_TwoSeparateCycles_ReportsOneFindingPerCycle()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject(CorePath)
            .WithProject(OtherPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, AppPath)
            .WithReference(CorePath, OtherPath)
            .WithReference(OtherPath, CorePath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Loops").Build();

        SelectionResult selection = Resolve(filter, graph);

        ResultAssertions.WithId(selection.Findings, "SEL003").Count.ShouldBe(2);
    }

    [Fact]
    public void Resolve_IncludeByFullPath_SelectsOnlyThatFolderWhenNamesRepeat()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject("src/Common/Common.csproj")
            .WithProject("lib/Common/Common.csproj")
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Common").Include("src/Common/Common.csproj").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe(["src/Common/Common.csproj"]);
    }

    [Fact]
    public void Resolve_IncludeByNameWhenNamesRepeat_SelectsEveryProjectWithThatName()
    {
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject("src/Common/Common.csproj")
            .WithProject("lib/Common/Common.csproj")
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Common").Include("Common").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects)
            .ShouldBe(["lib/Common/Common.csproj", "src/Common/Common.csproj"]);
    }

    [Fact]
    public void Resolve_IncludeMatchingNothing_ReportsWarningNamingFilterAndPattern()
    {
        ProjectGraph graph = new ProjectGraphFixture().WithProject(AppPath).Build();
        FilterSpec filter = FilterSpecBuilder.Named("Backend").Include("Missing").Build();

        SelectionResult selection = Resolve(filter, graph);

        selection.Projects.IsEmpty.ShouldBeTrue();
        Finding warning = ResultAssertions.WithId(selection.Findings, "SEL001").Single();
        warning.Severity.ShouldBe(Severity.Warning);
        warning.Message.ShouldContain("Backend");
        warning.Message.ShouldContain("Missing");
    }

    [Fact]
    public void Resolve_ExcludeMatchingNothing_ReportsWarningNamingPattern()
    {
        ProjectGraph graph = new ProjectGraphFixture().WithProject(AppPath).Build();
        FilterSpec filter = FilterSpecBuilder.Named("Backend").Exclude("Missing").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([AppPath]);
        Finding warning = ResultAssertions.WithId(selection.Findings, "SEL001").Single();
        warning.Message.ShouldContain("Missing");
    }

    [Fact]
    public void Resolve_EmptyGraph_SelectsNothingWithoutFindings()
    {
        ProjectGraph graph = new ProjectGraphFixture().Build();
        FilterSpec filter = FilterSpecBuilder.Named("Empty").Build();

        SelectionResult selection = Resolve(filter, graph);

        selection.Projects.IsEmpty.ShouldBeTrue();
        selection.Findings.ShouldBeEmpty();
    }

    [Fact]
    public void Resolve_TwoIncludeRules_SelectTheUnionOfBoth()
    {
        // Each include rule selects its own project: the second rule must not be dropped.
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(OtherPath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Both").Include("App").Include("Other").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([OtherPath, AppPath]);
    }

    [Fact]
    public void Resolve_IncludeWithDependenciesAndAPlainInclude_SelectsTheClosureAndTheOtherProject()
    {
        // The closure of the first rule and the plain match of the second are both in the selection.
        ProjectGraph graph = new ProjectGraphFixture()
            .WithProject(AppPath)
            .WithProject(LibPath)
            .WithProject(CorePath)
            .WithProject(OtherPath)
            .WithReference(AppPath, LibPath)
            .WithReference(LibPath, CorePath)
            .Build();
        FilterSpec filter = FilterSpecBuilder.Named("Both").Include("App", withDependencies: true).Include("Other").Build();

        SelectionResult selection = Resolve(filter, graph);

        ProjectGraphFixture.PathsOf(graph, selection.Projects).ShouldBe([OtherPath, AppPath, CorePath, LibPath]);
    }

    private SelectionResult Resolve(FilterSpec filter, ProjectGraph graph)
    {
        return ResultAssertions.ValueOf(resolver.Resolve(filter, graph));
    }
}

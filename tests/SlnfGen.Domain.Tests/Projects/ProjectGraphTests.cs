using Shouldly;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

public sealed class ProjectGraphTests
{
    [Fact]
    public void Closure_SingleProjectWithoutDependencies_ContainsOnlyRoot()
    {
        ProjectGraph graph = GraphFixture.Create(1);

        graph.Closure([0]).ToArray().ShouldBe([0]);
    }

    [Fact]
    public void Closure_Chain_FromFirstProject_ContainsAllInChain()
    {
        ProjectGraph graph = GraphFixture.Create(3, (0, 1), (1, 2));

        graph.Closure([0]).ToArray().ShouldBe([0, 1, 2]);
    }

    [Fact]
    public void Closure_Chain_FromMiddleProject_ExcludesUpstreamProjects()
    {
        ProjectGraph graph = GraphFixture.Create(3, (0, 1), (1, 2));

        graph.Closure([1]).ToArray().ShouldBe([1, 2]);
    }

    [Fact]
    public void Closure_Diamond_IncludesSharedDependencyOnce()
    {
        ProjectGraph graph = GraphFixture.Create(4, (0, 1), (0, 2), (1, 3), (2, 3));

        graph.Closure([0]).ToArray().ShouldBe([0, 1, 2, 3]);
    }

    [Fact]
    public void Closure_Cycle_TerminatesAndContainsBothMembers()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1), (1, 0));

        graph.Closure([0]).ToArray().ShouldBe([0, 1]);
    }

    [Fact]
    public void Closure_SelfLoop_TerminatesAndContainsOnlyRoot()
    {
        ProjectGraph graph = GraphFixture.Create(1, (0, 0));

        graph.Closure([0]).ToArray().ShouldBe([0]);
    }

    [Fact]
    public void Closure_MultipleRoots_UnionsTheirClosures()
    {
        ProjectGraph graph = GraphFixture.Create(4, (0, 1), (2, 3));

        graph.Closure([0, 2]).ToArray().ShouldBe([0, 1, 2, 3]);
    }

    [Fact]
    public void Closure_RootsAreIncludedEvenWhenTheyDependOnEachOther()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1));

        graph.Closure([0, 1]).ToArray().ShouldBe([0, 1]);
    }

    [Fact]
    public void Closure_DuplicateRoots_CountEachProjectOnce()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1));

        ProjectSet closure = graph.Closure([1, 1, 0, 0]);

        closure.Count.ShouldBe(2);
    }

    [Fact]
    public void Closure_EmptyRoots_IsEmpty()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1));

        graph.Closure([]).IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void Closure_FiveThousandProjectsAndTwentyThousandEdges_CompletesWithFullReach()
    {
        const int projectCount = 5000;
        List<(int Source, int Target)> edges = [];
        for (int id = 0; id < projectCount - 1; id++)
        {
            edges.Add((id, id + 1));
        }

        for (int index = 0; index < 15000; index++)
        {
            edges.Add((index * 7919 % projectCount, ((index * 104729) + 13) % projectCount));
        }

        ProjectGraph graph = GraphFixture.Create(projectCount, edges.ToArray());

        graph.Closure([0]).Count.ShouldBe(projectCount);
    }

    [Fact]
    public void DependenciesOf_ProjectWithoutDependencies_IsEmpty()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1));

        graph.DependenciesOf(1).IsEmpty.ShouldBeTrue();
    }

    [Fact]
    public void FindCycles_Acyclic_ReturnsNoCycles()
    {
        ProjectGraph graph = GraphFixture.Create(3, (0, 1), (1, 2), (0, 2));

        graph.FindCycles().ShouldBeEmpty();
    }

    [Fact]
    public void FindCycles_TwoProjectCycle_ReturnsBothMembers()
    {
        ProjectGraph graph = GraphFixture.Create(2, (0, 1), (1, 0));

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(1);
        cycles[0].ToArray().ShouldBe([0, 1]);
    }

    [Fact]
    public void FindCycles_ThreeProjectCycle_ReturnsAllThreeMembers()
    {
        ProjectGraph graph = GraphFixture.Create(3, (0, 1), (1, 2), (2, 0));

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(1);
        cycles[0].ToArray().ShouldBe([0, 1, 2]);
    }

    [Fact]
    public void FindCycles_SelfLoop_ReturnsSingleMemberCycle()
    {
        ProjectGraph graph = GraphFixture.Create(2, (1, 1));

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(1);
        cycles[0].ToArray().ShouldBe([1]);
    }

    [Fact]
    public void FindCycles_SingleProjectWithoutSelfLoop_IsNotACycle()
    {
        ProjectGraph graph = GraphFixture.Create(1);

        graph.FindCycles().ShouldBeEmpty();
    }

    [Fact]
    public void FindCycles_TwoDisjointCycles_ReturnsBothInAscendingOrder()
    {
        ProjectGraph graph = GraphFixture.Create(4, (2, 3), (3, 2), (0, 1), (1, 0));

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(2);
        cycles[0].ToArray().ShouldBe([0, 1]);
        cycles[1].ToArray().ShouldBe([2, 3]);
    }

    [Fact]
    public void FindCycles_CycleWithDownstreamProject_ExcludesDownstreamProject()
    {
        ProjectGraph graph = GraphFixture.Create(3, (0, 1), (1, 0), (1, 2));

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(1);
        cycles[0].ToArray().ShouldBe([0, 1]);
    }

    [Fact]
    public void FindCycles_SameGraphBuiltTwice_ReturnsSameOrder()
    {
        ProjectGraph first = GraphFixture.Create(4, (3, 2), (2, 3), (1, 0), (0, 1));
        ProjectGraph second = GraphFixture.Create(4, (0, 1), (1, 0), (2, 3), (3, 2));

        IReadOnlyList<IReadOnlyList<int>> firstCycles = first.FindCycles();
        IReadOnlyList<IReadOnlyList<int>> secondCycles = second.FindCycles();

        firstCycles.Select(cycle => cycle.ToArray()).ShouldBe(secondCycles.Select(cycle => cycle.ToArray()));
    }

    [Fact]
    public void FindCycles_LongCycleOfFiftyThousandProjects_ReturnsOneCycleWithAllMembers()
    {
        const int projectCount = 50000;
        List<(int Source, int Target)> edges = [];
        for (int id = 0; id < projectCount; id++)
        {
            edges.Add((id, (id + 1) % projectCount));
        }

        ProjectGraph graph = GraphFixture.Create(projectCount, edges.ToArray());

        IReadOnlyList<IReadOnlyList<int>> cycles = graph.FindCycles();

        cycles.Count.ShouldBe(1);
        cycles[0].Count.ShouldBe(projectCount);
    }

    [Fact]
    public void PathOf_ReturnsPathRegisteredForId()
    {
        ProjectGraph graph = GraphFixture.Create(2);

        graph.PathOf(1).ShouldBe(GraphFixture.PathFor(1));
    }

    [Fact]
    public void TryGetId_RegisteredPathWithDifferentCase_ReturnsId()
    {
        ProjectGraph graph = GraphFixture.Create(2);

        graph.TryGetId(ProjectPath.From("PROJECT1/project1.CSPROJ"), out int id).ShouldBeTrue();

        id.ShouldBe(1);
    }

    [Fact]
    public void TryGetId_UnknownPath_ReturnsFalse()
    {
        ProjectGraph graph = GraphFixture.Create(2);

        graph.TryGetId(ProjectPath.From("Unknown/Unknown.csproj"), out _).ShouldBeFalse();
    }
}

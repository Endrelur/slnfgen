using Shouldly;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Domain.Tests.Projects;

/// <summary>
/// Guards the allocation of <see cref="ProjectGraph.Closure"/> on a large synthetic graph. The closure should allocate only its
/// result set, because the work array comes from the shared pool and the walk itself allocates nothing.
/// </summary>
/// <remarks>
/// This guard counts allocations on the test thread only, on purpose: Closure runs on one thread, and the measurement must
/// not include the allocations of other tests that run at the same time. The generate guard in the integration tests
/// counts the whole process, because its project reads run on several threads.
/// </remarks>
public sealed class ProjectGraphClosureAllocationTests
{
    private const int ProjectCount = 5000;
    private const int EdgeCount = 20000;
    private const long ConstantSlackBytes = 256;
    private const uint SeedState = 12345;
    private const uint MultiplierState = 1664525;
    private const uint IncrementState = 1013904223;

    [Fact]
    public void Closure_SyntheticGraphOfFiveThousandProjects_AllocatesNoMoreThanItsResultSet()
    {
        ProjectGraph graph = SyntheticGraph();
        int[] roots = [0];
        _ = graph.Closure(roots);

        long beforeResultSet = GC.GetAllocatedBytesForCurrentThread();
        var resultSet = new ProjectSet(capacity: ProjectCount);
        long resultSetBytes = GC.GetAllocatedBytesForCurrentThread() - beforeResultSet;

        long beforeClosure = GC.GetAllocatedBytesForCurrentThread();
        ProjectSet closure = graph.Closure(roots);
        long closureBytes = GC.GetAllocatedBytesForCurrentThread() - beforeClosure;

        GC.KeepAlive(resultSet);
        closure.Count.ShouldBeGreaterThan(1, "the synthetic graph should reach more than the root");
        closureBytes.ShouldBeLessThanOrEqualTo(
            resultSetBytes + ConstantSlackBytes,
            $"closure allocated {closureBytes} bytes; a result set of {ProjectCount} projects is {resultSetBytes} bytes");
    }

    private static ProjectGraph SyntheticGraph()
    {
        var builder = new ProjectGraphBuilder();
        for (int projectId = 0; projectId < ProjectCount; projectId++)
        {
            _ = builder.AddProject(ProjectPath.From($"src/P{projectId}/P{projectId}.csproj"));
        }

        uint state = SeedState;
        for (int edge = 0; edge < EdgeCount; edge++)
        {
            int source = NextIndex(ref state);
            int target = NextIndex(ref state);
            _ = builder.AddDependency(source, target);
        }

        return builder.Build();
    }

    private static int NextIndex(ref uint state)
    {
        state = (state * MultiplierState) + IncrementState;
        return (int)(state % ProjectCount);
    }
}

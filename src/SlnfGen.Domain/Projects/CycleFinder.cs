namespace SlnfGen.Domain.Projects;

/// <summary>
/// Finds dependency cycles with Tarjan's strongly connected components algorithm. It keeps its own stack instead of
/// recursing, so a very long dependency chain cannot overflow the call stack.
/// </summary>
internal sealed class CycleFinder(ProjectGraph graph)
{
    private const int Unvisited = -1;

    private readonly int[] discoveryIndices = CreateUnvisitedIndices(graph.Count);
    private readonly int[] lowLinks = new int[graph.Count];
    private readonly bool[] isOnComponentStack = new bool[graph.Count];
    private readonly int[] componentStack = new int[graph.Count];
    private readonly int[] callStackProjects = new int[graph.Count];
    private readonly int[] callStackNextEdges = new int[graph.Count];
    private readonly List<IReadOnlyList<int>> cycles = [];
    private int componentStackSize;
    private int callStackSize;
    private int nextDiscoveryIndex;

    /// <summary>
    /// Runs the search over every project and returns the cycles it found.
    /// </summary>
    /// <returns>Each cycle as ascending ids, ordered by the smallest id in each cycle.</returns>
    public IReadOnlyList<IReadOnlyList<int>> Find()
    {
        for (int projectId = 0; projectId < graph.Count; projectId++)
        {
            if (discoveryIndices[projectId] == Unvisited)
            {
                Explore(root: projectId);
            }
        }

        return cycles.OrderBy(cycle => cycle[0]).ToList();
    }

    private static int[] CreateUnvisitedIndices(int projectCount)
    {
        int[] indices = new int[projectCount];
        Array.Fill(indices, Unvisited);
        return indices;
    }

    private void Explore(int root)
    {
        EnterProject(projectId: root);
        while (callStackSize > 0)
        {
            int current = callStackProjects[callStackSize - 1];
            int nextEdge = callStackNextEdges[callStackSize - 1];
            ReadOnlySpan<int> dependencies = graph.DependenciesOf(current);
            if (nextEdge < dependencies.Length)
            {
                callStackNextEdges[callStackSize - 1] = nextEdge + 1;
                FollowReference(source: current, target: dependencies[nextEdge]);
            }
            else
            {
                LeaveProject(projectId: current);
            }
        }
    }

    private void FollowReference(int source, int target)
    {
        if (discoveryIndices[target] == Unvisited)
        {
            EnterProject(projectId: target);
        }
        else if (isOnComponentStack[target])
        {
            lowLinks[source] = Math.Min(lowLinks[source], discoveryIndices[target]);
        }
    }

    private void EnterProject(int projectId)
    {
        discoveryIndices[projectId] = nextDiscoveryIndex;
        lowLinks[projectId] = nextDiscoveryIndex;
        nextDiscoveryIndex++;

        componentStack[componentStackSize] = projectId;
        componentStackSize++;
        isOnComponentStack[projectId] = true;

        callStackProjects[callStackSize] = projectId;
        callStackNextEdges[callStackSize] = 0;
        callStackSize++;
    }

    private void LeaveProject(int projectId)
    {
        callStackSize--;
        if (lowLinks[projectId] == discoveryIndices[projectId])
        {
            RecordComponentRootedAt(projectId);
        }

        if (callStackSize > 0)
        {
            int parent = callStackProjects[callStackSize - 1];
            lowLinks[parent] = Math.Min(lowLinks[parent], lowLinks[projectId]);
        }
    }

    private void RecordComponentRootedAt(int root)
    {
        List<int> members = [];
        int member;
        do
        {
            componentStackSize--;
            member = componentStack[componentStackSize];
            isOnComponentStack[member] = false;
            members.Add(member);
        }
        while (member != root);

        bool isSelfLoop = graph.DependenciesOf(root).Contains(root);
        if (members.Count > 1 || isSelfLoop)
        {
            members.Sort();
            cycles.Add(members);
        }
    }
}

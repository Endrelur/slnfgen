using SlnfGen.Domain.Results;

namespace SlnfGen.Domain.Projects;

/// <summary>
/// Collects projects and their references, then produces an immutable <see cref="ProjectGraph"/>.
/// </summary>
/// <remarks>
/// A project's identity is its full normalised path, so two projects with the same file name in different folders
/// are different projects. Adding a project that is already registered is rejected.
/// </remarks>
public sealed class ProjectGraphBuilder
{
    private readonly List<ProjectPath> paths = [];
    private readonly Dictionary<ProjectPath, int> idsByPath = [];
    private readonly List<(int Source, int Target)> edges = [];

    /// <summary>
    /// Starts a builder that has no projects and no references yet.
    /// </summary>
    public ProjectGraphBuilder()
    {
    }

    /// <summary>
    /// Registers a project and assigns its id.
    /// </summary>
    /// <param name="path">The normalised path that identifies the project.</param>
    /// <returns>The new id, or an <see cref="ErrorCode.InvalidArgument"/> failure when the path is already registered.</returns>
    public Result<int> AddProject(ProjectPath path)
    {
        if (idsByPath.ContainsKey(path))
        {
            Error duplicate = new(
                Code: ErrorCode.InvalidArgument,
                Message: $"Project '{path}' was added twice. A project is identified by its full path.",
                Path: path.Value);
            return Result.Failure<int>(duplicate);
        }

        int id = paths.Count;
        paths.Add(path);
        idsByPath.Add(path, id);
        return Result.Success(id);
    }

    /// <summary>
    /// Records that one project references another.
    /// </summary>
    /// <param name="source">The id of the referencing project.</param>
    /// <param name="target">The id of the referenced project.</param>
    /// <returns>Success, or an <see cref="ErrorCode.InvalidArgument"/> failure when either id is not registered.</returns>
    public Result AddDependency(int source, int target)
    {
        if (!IsRegisteredId(source))
        {
            return Result.FromError(UnknownIdError(source));
        }

        if (!IsRegisteredId(target))
        {
            return Result.FromError(UnknownIdError(target));
        }

        edges.Add((source, target));
        return Result.Success();
    }

    /// <summary>
    /// Produces the graph from the projects and references added so far. Duplicate references are collapsed and
    /// each project's dependencies are ordered by target id.
    /// </summary>
    /// <returns>An immutable graph that is independent of later changes to this builder.</returns>
    public ProjectGraph Build()
    {
        var sortedEdges = edges
            .Distinct()
            .OrderBy(edge => edge.Source)
            .ThenBy(edge => edge.Target)
            .ToList();

        int[] offsets = CountOffsets(sortedEdges);
        int[] targets = sortedEdges.Select(edge => edge.Target).ToArray();
        Dictionary<ProjectPath, int> graphIds = new(idsByPath);

        return new ProjectGraph(paths: paths.ToArray(), idsByPath: graphIds, offsets: offsets, targets: targets);
    }

    private bool IsRegisteredId(int id)
    {
        return id >= 0 && id < paths.Count;
    }

    private Error UnknownIdError(int id)
    {
        return new Error(
            Code: ErrorCode.InvalidArgument,
            Message: $"Project id {id} is not registered. The builder holds {paths.Count} projects.",
            Path: null);
    }

    private int[] CountOffsets(List<(int Source, int Target)> sortedEdges)
    {
        int[] offsets = new int[paths.Count + 1];
        foreach ((int source, _) in sortedEdges)
        {
            offsets[source + 1]++;
        }

        for (int id = 1; id < offsets.Length; id++)
        {
            offsets[id] += offsets[id - 1];
        }

        return offsets;
    }
}

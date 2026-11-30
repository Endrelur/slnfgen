using Shouldly;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds small project graphs from path text, so that a test reads like the solution it describes.
/// </summary>
internal sealed class ProjectGraphFixture
{
    private readonly ProjectGraphBuilder builder = new();
    private readonly Dictionary<ProjectPath, int> idsByPath = [];

    /// <summary>
    /// Adds a project to the graph under construction.
    /// </summary>
    /// <param name="path">The project path, relative to the solution directory.</param>
    /// <returns>This fixture, for chaining.</returns>
    public ProjectGraphFixture WithProject(string path)
    {
        var projectPath = ProjectPath.From(path);
        bool wasAdded = builder.AddProject(projectPath).TryGetValue(out int projectId);
        wasAdded.ShouldBeTrue();
        idsByPath.Add(projectPath, projectId);
        return this;
    }

    /// <summary>
    /// Adds a project reference between two projects that were already added.
    /// </summary>
    /// <param name="source">The referencing project.</param>
    /// <param name="target">The referenced project.</param>
    /// <returns>This fixture, for chaining.</returns>
    public ProjectGraphFixture WithReference(string source, string target)
    {
        int sourceId = idsByPath[ProjectPath.From(source)];
        int targetId = idsByPath[ProjectPath.From(target)];
        builder.AddDependency(source: sourceId, target: targetId).IsSuccess.ShouldBeTrue();
        return this;
    }

    /// <summary>
    /// Produces the graph built so far.
    /// </summary>
    /// <returns>The immutable graph.</returns>
    public ProjectGraph Build()
    {
        return builder.Build();
    }

    /// <summary>
    /// Lists the paths of the projects in a set, in ordinal order, so that assertions do not depend on ids.
    /// </summary>
    /// <param name="graph">The graph the set was built on.</param>
    /// <param name="projects">The set of project ids.</param>
    /// <returns>The project paths, sorted.</returns>
    public static string[] PathsOf(ProjectGraph graph, ProjectSet projects)
    {
        return projects
            .ToArray()
            .Select(projectId => graph.PathOf(projectId).Value)
            .Order(StringComparer.Ordinal)
            .ToArray();
    }
}

using SlnfGen.Contracts.Projects;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Describes one solution and the references of each of its projects, so that a test can state a solution in a few
/// lines and then wire it into the reader substitutes.
/// </summary>
internal sealed class SolutionFixture(string fullPath)
{
    private readonly List<ProjectPath> projects = [];
    private readonly List<SolutionWebSite> webSites = [];
    private readonly Dictionary<ProjectPath, Result<ProjectReferences>> readsByProject = [];

    /// <summary>
    /// Gets the full path of the solution file.
    /// </summary>
    public string FullPath => fullPath;

    /// <summary>
    /// Gets the folder that holds the solution file. Project paths are relative to it.
    /// </summary>
    public string Directory => ProjectPath.From(fullPath).Directory.Value;

    /// <summary>
    /// Gets the solution model that the solution reader returns for this solution.
    /// </summary>
    public SolutionModel Model => new(FullPath: fullPath, Directory: Directory, Projects: projects, WebSites: webSites);

    /// <summary>
    /// Gets the result that the project reader returns for each project, keyed by project path.
    /// </summary>
    public IReadOnlyDictionary<ProjectPath, Result<ProjectReferences>> ReadsByProject => readsByProject;

    /// <summary>
    /// Adds a project whose file reads cleanly and references the given projects.
    /// </summary>
    /// <param name="path">The project path, relative to the solution folder.</param>
    /// <param name="references">The referenced project paths, relative to the solution folder.</param>
    /// <returns>This fixture, for chaining.</returns>
    public SolutionFixture WithProject(string path, params string[] references)
    {
        var project = ProjectPath.From(path);
        IReadOnlyList<ProjectPath> resolved = references.Select(ProjectPath.From).ToList();
        var projectReferences = new ProjectReferences(Project: project, Resolved: resolved, Unresolved: []);
        return AddProject(project, Result.Success(projectReferences));
    }

    /// <summary>
    /// Adds a project that has one reference the reader cannot resolve.
    /// </summary>
    /// <param name="path">The project path, relative to the solution folder.</param>
    /// <param name="include">The reference text as written in the project file.</param>
    /// <param name="reason">Why the reference cannot be resolved.</param>
    /// <param name="kind">The kind of reference, which decides the severity of its finding.</param>
    /// <returns>This fixture, for chaining.</returns>
    public SolutionFixture WithUnresolvedReference(
        string path,
        string include,
        string reason,
        UnresolvedReferenceKind kind)
    {
        var project = ProjectPath.From(path);
        IReadOnlyList<UnresolvedReference> unresolved =
            [new UnresolvedReference(Include: include, Reason: reason, Kind: kind)];
        var projectReferences = new ProjectReferences(Project: project, Resolved: [], Unresolved: unresolved);
        return AddProject(project, Result.Success(projectReferences));
    }

    /// <summary>
    /// Adds a project whose file reads cleanly and carries the given unresolved references, each with its own kind and line.
    /// </summary>
    /// <param name="path">The project path, relative to the solution folder.</param>
    /// <param name="unresolved">The references the reader could not turn into edges, as the reader reports them.</param>
    /// <returns>This fixture, for chaining.</returns>
    public SolutionFixture WithUnresolved(string path, params UnresolvedReference[] unresolved)
    {
        var project = ProjectPath.From(path);
        var projectReferences = new ProjectReferences(Project: project, Resolved: [], Unresolved: unresolved);
        return AddProject(project, Result.Success(projectReferences));
    }

    /// <summary>
    /// Adds a project whose file cannot be read.
    /// </summary>
    /// <param name="path">The project path, relative to the solution folder.</param>
    /// <param name="message">What went wrong when the reader tried the file.</param>
    /// <returns>This fixture, for chaining.</returns>
    public SolutionFixture WithUnreadableProject(string path, string message)
    {
        var project = ProjectPath.From(path);
        var error = new Error(Code: ErrorCode.ProjectUnreadable, Message: message, Path: path);
        return AddProject(project, Result.Failure<ProjectReferences>(error));
    }

    /// <summary>
    /// Adds a solution entry that is a web address, which the solution reader keeps apart from the projects.
    /// </summary>
    /// <param name="name">The name the solution gives the entry.</param>
    /// <param name="address">The address of the entry.</param>
    /// <returns>This fixture, for chaining.</returns>
    public SolutionFixture WithWebSite(string? name, string address)
    {
        webSites.Add(new SolutionWebSite(Name: name, Address: address));
        return this;
    }

    private SolutionFixture AddProject(ProjectPath project, Result<ProjectReferences> read)
    {
        projects.Add(project);
        readsByProject.Add(project, read);
        return this;
    }
}

using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Builds the dependency graph of one solution from the read results of its projects, and records a finding for every
/// reference the graph cannot hold. Runs on one thread so that the graph is the same however the files were read.
/// </summary>
/// <remarks>
/// Project ids are the positions of the projects in the solution, because the graph builder assigns ids in the order
/// projects are added.
/// </remarks>
internal sealed class SolutionGraphAssembler(
    IReadOnlyList<ProjectPath> projects,
    IReadOnlyList<Result<ProjectReferences>> reads,
    List<Finding> findings)
{
    private readonly ProjectGraphBuilder builder = new();
    private readonly Dictionary<ProjectPath, int> projectIds = [];
    private readonly HashSet<(UnresolvedReferenceKind Kind, string Include)> reportedImports = [];
    private readonly ImportFindingAggregator importFindings = new();
    private readonly SdkFindingAggregator sdkFindings = new();

    /// <summary>
    /// Builds the graph of the solution.
    /// </summary>
    /// <returns>The graph, or a failure when the graph builder rejects a project or a reference.</returns>
    public Result<ProjectGraph> Build()
    {
        Result registration = RegisterProjects();
        if (registration.TryGetError(out Error registrationError))
        {
            return Result.Failure<ProjectGraph>(registrationError);
        }

        for (int sourceId = 0; sourceId < projects.Count; sourceId++)
        {
            Result connection = ConnectProject(sourceId);
            if (connection.TryGetError(out Error connectionError))
            {
                return Result.Failure<ProjectGraph>(connectionError);
            }
        }

        importFindings.AddFindings(findings);
        sdkFindings.AddFindings(findings);

        return Result.Success(builder.Build());
    }

    private Result RegisterProjects()
    {
        foreach (ProjectPath project in projects)
        {
            Result<int> added = builder.AddProject(project);
            if (added.TryGetError(out Error addError))
            {
                return Result.FromError(addError);
            }

            added.TryGetValue(out int projectId);
            projectIds.Add(project, projectId);
        }

        return Result.Success();
    }

    private Result ConnectProject(int sourceId)
    {
        ProjectPath source = projects[sourceId];
        Result<ProjectReferences> read = reads[sourceId];
        if (!read.TryGetValue(out ProjectReferences? references))
        {
            read.TryGetError(out Error readError);
            findings.Add(SolutionFindings.ProjectUnreadable(source, readError));
            return Result.Success();
        }

        sdkFindings.BeginProject();
        foreach (UnresolvedReference unresolved in references.Unresolved)
        {
            AddUnresolvedFinding(source, unresolved);
        }

        foreach (ProjectPath target in references.Resolved)
        {
            Result connected = ConnectReference(sourceId: sourceId, source: source, target: target);
            if (connected.IsFailure)
            {
                return connected;
            }
        }

        return Result.Success();
    }

    /// <summary>
    /// Records the finding for one unresolved reference. An imported file is shared by many projects, so its warning is
    /// recorded once per solution, not once per project that imports it.
    /// </summary>
    /// <param name="source">The project that holds the reference.</param>
    /// <param name="unresolved">The reference, as the reader reports it.</param>
    private void AddUnresolvedFinding(ProjectPath source, UnresolvedReference unresolved)
    {
        sdkFindings.Add(unresolved);
        if (unresolved.Kind == UnresolvedReferenceKind.SdkNotRead)
        {
            return;
        }

        if (unresolved.Kind == UnresolvedReferenceKind.OperatingSystemEdge)
        {
            findings.Add(SolutionFindings.OperatingSystemEdgeIn(source, unresolved));
            return;
        }

        if (!SolutionFindings.IsImportWarning(unresolved.Kind))
        {
            findings.Add(SolutionFindings.UnresolvedReferenceIn(source, unresolved));
            return;
        }

        if (unresolved.Kind == UnresolvedReferenceKind.UnfollowedImportReference)
        {
            if (reportedImports.Add((unresolved.Kind, unresolved.Include)))
            {
                findings.Add(SolutionFindings.ImportWarning(unresolved));
            }

            return;
        }

        importFindings.Add(unresolved);
    }

    private Result ConnectReference(int sourceId, ProjectPath source, ProjectPath target)
    {
        if (!projectIds.TryGetValue(target, out int targetId))
        {
            findings.Add(SolutionFindings.ReferenceOutsideSolution(source: source, target: target));
            return Result.Success();
        }

        return builder.AddDependency(source: sourceId, target: targetId);
    }
}

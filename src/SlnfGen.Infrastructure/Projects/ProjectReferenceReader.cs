using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using SlnfGen.Infrastructure.Projects.Evaluation;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Reads the references of one project file without evaluating MSBuild.
/// </summary>
internal sealed class ProjectReferenceReader(ImportIndex imports, EvaluationRun run, bool followImports) : IProjectReferenceReader
{
    private const string ProjectDescription = "Project file";

    /// <summary>
    /// Reads the references of the project described by a request.
    /// </summary>
    /// <param name="request">The project to read and the properties needed to resolve its references.</param>
    /// <returns>The references, or a failure when the project file is missing, malformed or contains a DTD.</returns>
    public Result<ProjectReferences> Read(ProjectReadRequest request)
    {
        var solutionDirectory = ProjectPath.From(request.SolutionDirectory);
        ProjectPath projectFile = solutionDirectory.Combine(request.Project.Value);
        if (!File.Exists(projectFile.Value) && !Directory.Exists(projectFile.Value))
        {
            return Result.Failure<ProjectReferences>(new Error(
                Code: ErrorCode.ProjectUnreadable,
                Message: $"Project file '{ReferenceText.Shorten(projectFile.Value)}' does not exist. "
                    + "Check the solution, or remove the project from the filter.",
                Path: projectFile.Value));
        }

        if (followImports)
        {
            return ReadEvaluated(request, projectFile, solutionDirectory);
        }

        ReferenceResolver resolver = new(
            projectDirectory: projectFile.Directory,
            solutionDirectory: solutionDirectory,
            userProperties: request.Properties);
        ProjectFileScanner scanner = new(resolver);
        BoundaryFailure failure = new(ErrorCode.ProjectUnreadable, projectFile.Value, ProjectDescription);
        return BoundedFileReader.Read(
            projectFile.Value,
            FileSizeLimits.SolutionAndProjectBytes,
            failure,
            stream => ProjectXmlFile.Scan(stream, request.Project, scanner))
            .Map(scan => WithImportFindings(scan, projectFile, solutionDirectory));
    }

    private Result<ProjectReferences> ReadEvaluated(ProjectReadRequest request, ProjectPath projectFile, ProjectPath solutionDirectory)
    {
        run.BindSolution(solutionDirectory.Value);
        var evaluator = new ProjectEvaluator(run, solutionDirectory, request.Properties, request.SolutionProjects);
        BoundaryFailure failure = new(ErrorCode.ProjectUnreadable, projectFile.Value, ProjectDescription);
        return BoundedFileReader.Read(
            projectFile.Value,
            FileSizeLimits.SolutionAndProjectBytes,
            failure,
            stream => DocumentParser.Read(stream, projectFile.Value, isProject: true, names: run.XmlNames))
            .Map(document => WithIgnoredImports(evaluator.Evaluate(document, projectFile, request.Project), document, projectFile, solutionDirectory));
    }

    /// <summary>
    /// Adds the warning for the Import elements of the project file that were not read, so that the project says what it skipped.
    /// </summary>
    private static ProjectReferences WithIgnoredImports(
        ProjectReferences references,
        ProjectDocument document,
        ProjectPath projectFile,
        ProjectPath solutionDirectory)
    {
        if (document.IgnoredImports == 0)
        {
            return references;
        }

        List<UnresolvedReference> unresolved =
        [
            .. references.Unresolved,
            new UnresolvedReference(
                Include: ProjectPath.Relative(solutionDirectory, projectFile).Value,
                Reason: ImportLimits.TooManyImportsReason,
                Kind: UnresolvedReferenceKind.ImportLimit),
        ];
        return new ProjectReferences(Project: references.Project, Resolved: references.Resolved, Unresolved: unresolved);
    }

    private ProjectReferences WithImportFindings(ProjectScan scan, ProjectPath projectFile, ProjectPath solutionDirectory)
    {
        IReadOnlyList<UnresolvedReference> findings = imports.Analyze(
            projectFile.Value,
            projectFile.Directory.Value,
            scan.Facts,
            solutionDirectory.Value);
        if (findings.Count == 0)
        {
            return scan.References;
        }

        List<UnresolvedReference> unresolved = [.. scan.References.Unresolved, .. findings];
        return new ProjectReferences(
            Project: scan.References.Project,
            Resolved: scan.References.Resolved,
            Unresolved: unresolved);
    }
}

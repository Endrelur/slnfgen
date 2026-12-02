using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates one project: the slice of its own statements and of the imports they lead to, then its item groups, and turns the
/// result into the references that the graph uses. The slice holds only what can change a ProjectReference, so nothing else is
/// evaluated or reported.
/// </summary>
/// <param name="run">The run that shares the parsed files and the answers about the disk.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
/// <param name="configuredProperties">The properties that the configuration sets, which win over every file.</param>
internal sealed class ProjectEvaluator(
    EvaluationRun run,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configuredProperties)
{
    private const string DirectoryBuildPropsFile = "Directory.Build.props";
    private const string DirectoryBuildTargetsFile = "Directory.Build.targets";

    /// <summary>
    /// Evaluates a parsed project.
    /// </summary>
    /// <param name="document">The project file, parsed.</param>
    /// <param name="fullPath">The full path of the project file.</param>
    /// <param name="project">The project, relative to the solution.</param>
    /// <returns>The references of the project, resolved and unresolved.</returns>
    public ProjectReferences Evaluate(ProjectDocument document, ProjectPath fullPath, ProjectPath project)
    {
        var source = SourceFile.Of(fullPath);
        var body = FileOutline.Of(document.Body, source, run);
        ChainRelevance chain = run.Chains.For(ChainKeyOf(body, source), run);
        List<string> reached = [];
        while (true)
        {
            var scope = ProjectScope.Of(chain, body, reached, run, configuredProperties);
            ProjectState state = new(source, solutionDirectory, run, configuredProperties, scope, body);
            NoteExternalImports(body, state);
            state.ImportChain.Add(source.FullPath);
            IReadOnlyList<Statement> slice = new StatementSlicer(scope.Names, body, run).Slice(document.Body);
            new PropertyPass(state).Walk(slice, source, Verdict.True, level: 0);
            if (scope.Misses.Count == 0)
            {
                new ItemPass(state).Run();
                return Collect(state, project);
            }

            reached.AddRange(scope.Misses);
        }
    }

    private ChainKey ChainKeyOf(FileOutline body, SourceFile source)
    {
        bool props = false;
        bool targets = false;
        foreach (OutlineSite site in body.Imports)
        {
            var import = (ImportStatement)site.Statement;
            props |= import.Kind == ImportKind.CommonProps;
            targets |= import.Kind == ImportKind.CommonTargets;
        }

        string? propsPath = props ? run.Probes.FileAbove(DirectoryBuildPropsFile, source.Directory) : null;
        string? targetsPath = targets ? run.Probes.FileAbove(DirectoryBuildTargetsFile, source.Directory) : null;
        return new ChainKey(propsPath, targetsPath, configuredProperties);
    }

    private static void NoteExternalImports(FileOutline body, ProjectState state)
    {
        foreach (OutlineSite site in body.Imports)
        {
            var import = (ImportStatement)site.Statement;
            if (import.Kind == ImportKind.External)
            {
                state.Diagnostics.Reference(
                    UnresolvedReferenceKind.Import,
                    import.ProjectText,
                    "imported file is not scanned for references",
                    import.Line);
            }
        }
    }

    private ProjectReferences Collect(ProjectState state, ProjectPath project)
    {
        ReferenceCollector collector = new();
        foreach (ProjectPath target in state.References.Targets)
        {
            collector.AddResolved(ProjectPath.Relative(solutionDirectory, target));
        }

        foreach (UnresolvedReference finding in state.Diagnostics.Findings)
        {
            collector.AddUnresolved(finding);
        }

        return collector.Build(project);
    }
}

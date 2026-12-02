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
/// <param name="solutionProjects">The projects of the solution, relative to its folder, or null when not given.</param>
internal sealed class ProjectEvaluator(
    EvaluationRun run,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configuredProperties,
    IReadOnlySet<ProjectPath>? solutionProjects)
{
    // Each pass that starts again has reached a file that no earlier pass reached, by following an import, and a pass follows
    // at most 64 files, so the inputs we know of end within 65 passes. The limit is a guard: past it, the files of the last
    // pass that were not read are reported and the project is finished with what was read.
    private const int MaxPasses = 65;
    private static readonly string MaxPassesText = MaxPasses.ToString(System.Globalization.CultureInfo.InvariantCulture);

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
        for (int pass = 1; ; pass++)
        {
            run.CountPass();
            var scope = ProjectScope.Of(chain, body, reached, run, configuredProperties);
            ProjectState state = new(source, solutionDirectory, run, configuredProperties, scope, body, solutionProjects);
            NoteExternalImports(body, state);
            state.ImportChain.Add(source.FullPath);
            IReadOnlyList<Statement> slice = new StatementSlicer(scope.Names, body, run).Slice(document.Body);
            new PropertyPass(state).Walk(slice, source, Verdict.True, level: 0);
            if (scope.Misses.Count == 0 || pass == MaxPasses)
            {
                NoteUnreadMisses(scope, state);
                new ItemPass(state).Run();
                return Collect(state, project);
            }

            reached.AddRange(scope.Misses);
        }
    }

    /// <summary>
    /// Reports the files of the last pass that were not read because the pass limit was reached. A pass that ends normally
    /// has none.
    /// </summary>
    private static void NoteUnreadMisses(ProjectScope scope, ProjectState state)
    {
        if (scope.Misses.Count > 0)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.ImportLimit,
                scope.Misses[0],
                line: 0,
                "the evaluation found new imported files in {0} passes, so the rest is not read",
                MaxPassesText);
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

        return run.ChainKeys.For(source.Directory, props, targets, run, configuredProperties);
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
            collector.AddResolved(run.RelativePaths.Of(solutionDirectory, target));
        }

        foreach (UnresolvedReference finding in state.Diagnostics.Findings)
        {
            collector.AddUnresolved(finding);
        }

        return collector.Build(project);
    }
}

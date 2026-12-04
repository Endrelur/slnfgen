using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Runs one evaluation of a project: the slice of its statements, then its item groups. A pass that reaches a file its relevant
/// names do not account for starts again with that file accounted for, so one evaluation can take several passes.
/// </summary>
/// <param name="run">The run that shares the parsed files and the answers about the disk.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
/// <param name="solutionProjects">The projects of the solution, relative to its folder, or null when not given.</param>
/// <param name="document">The project file, parsed.</param>
/// <param name="source">The project file as a source of statements.</param>
/// <param name="body">The outline of the project file.</param>
/// <param name="chain">The relevance of the project's chain.</param>
/// <param name="globals">The names of the configured properties, the only global names that relevance uses.</param>
internal sealed class EvaluationPasses(
    EvaluationRun run,
    ProjectPath solutionDirectory,
    IReadOnlySet<ProjectPath>? solutionProjects,
    ProjectDocument document,
    SourceFile source,
    FileOutline body,
    ChainRelevance chain,
    GlobalNames globals)
{
    // Each pass that starts again has reached a file that no earlier pass reached, by following an import, and a pass follows
    // at most PropertyPass.MaxImports files, so the inputs we know of end within MaxImports + 1 passes. The limit is a guard:
    // past it, the files of the last pass that were not read are reported and the project is finished with what was read.
    private const int MaxPasses = PropertyPass.MaxImports + 1;
    private static readonly string MaxPassesText = MaxPasses.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the files outside the chain that the evaluations of the project reached, so that a later evaluation starts with
    /// them accounted for.
    /// </summary>
    public List<string> Reached { get; } = [];

    /// <summary>
    /// Makes the scope of the first pass of the first evaluation.
    /// </summary>
    /// <returns>The scope.</returns>
    public ProjectScope FirstScope()
    {
        return ProjectScope.Of(chain, body, Reached, run, globals);
    }

    /// <summary>
    /// Runs one evaluation.
    /// </summary>
    /// <param name="first">The scope of the first pass.</param>
    /// <param name="properties">The global properties of the evaluation: the configured ones, and the dimension values.</param>
    /// <param name="keepsMarks">True when the evaluation records the marked texts of the values that read an undefined
    /// property.</param>
    /// <param name="otherSystems">The operating systems that share the evaluation when the scope reads the operating system,
    /// or none.</param>
    /// <param name="last">The scope of the last pass, whose names a further evaluation of the project can start with.</param>
    /// <returns>The state at the end of the evaluation.</returns>
    public ProjectState Evaluate(
        ProjectScope first,
        IReadOnlyDictionary<string, string> properties,
        Func<ProjectScope, bool> keepsMarks,
        IReadOnlyList<string> otherSystems,
        out ProjectScope last)
    {
        ProjectScope scope = first;
        for (int pass = 1; ; pass++)
        {
            run.CountPass();
            ProjectState state = new(
                source,
                solutionDirectory,
                run,
                properties,
                scope,
                body,
                solutionProjects,
                keepsMarks: keepsMarks(scope));
            if (otherSystems.Count > 0 && (scope.Names.Contains(OperatingSystems.ReadName) || scope.Names.Contains(OperatingSystems.FunctionReadName)))
            {
                state.ShareSystems(otherSystems, properties);
            }

            NoteExternalImports(state);
            state.ImportChain.Add(source.FullPath);
            IReadOnlyList<Statement> slice = new StatementSlicer(scope.Names, body, run).Slice(document.Body);
            new PropertyPass(state).Walk(slice, source, Verdict.True, level: 0);
            if (scope.Misses.Count == 0 || pass == MaxPasses)
            {
                NoteUnreadMisses(scope, state);
                new ItemPass(state).Run();
                state.Views?.CheckDirectReads();
                last = scope;
                return state;
            }

            Reached.AddRange(scope.Misses);
            scope = ProjectScope.Of(chain, body, Reached, run, globals);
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

    private void NoteExternalImports(ProjectState state)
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
}

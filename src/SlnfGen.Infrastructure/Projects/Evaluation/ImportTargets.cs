using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Decides what an import leads to from the importing file alone, when its path reads only that file's own reserved
/// properties, as most imports do. The answer is the same for every project, so the slice can follow the import before any
/// project is evaluated.
/// </summary>
internal static class ImportTargets
{
    private static readonly IReadOnlyDictionary<string, string> NoProperties =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Decides what an import of kind File leads to.
    /// </summary>
    /// <param name="import">The import.</param>
    /// <param name="file">The file that holds the import.</param>
    /// <param name="run">The run, which parses the path and answers questions about the disk.</param>
    /// <returns>The outcome, or the dynamic outcome when the path reads another property.</returns>
    public static StaticImport Resolve(ImportStatement import, SourceFile file, EvaluationRun run)
    {
        Template path = run.Expressions.Template(import.ProjectText);
        foreach (string name in path.ReadNames)
        {
            if (!ReservedProperties.IsOfThisFile(name))
            {
                return StaticImport.Dynamic;
            }
        }

        ValueOutcome value = path.LiteralText is { } literal
            ? ValueOutcome.Known(literal)
            : ExpanderFor(file, run).Expand(path, file, import.Line);
        if (!value.IsKnown)
        {
            return new StaticImport(StaticImportKind.Undecided, FullPath: null);
        }

        string text = value.Text!.Trim();
        if (text.Length == 0)
        {
            return new StaticImport(StaticImportKind.Nothing, FullPath: null);
        }

        if (text.IndexOfAny(['*', '?']) >= 0)
        {
            return new StaticImport(StaticImportKind.Undecided, FullPath: null);
        }

        return new StaticImport(StaticImportKind.File, ProjectPath.From(file.Directory).Combine(text).Value);
    }

    private static TemplateExpander ExpanderFor(SourceFile file, EvaluationRun run)
    {
        // The path reads only the file's own reserved properties, so nothing is undefined and nothing is reported.
        var environment = new PropertyEnvironment(NoProperties);
        var diagnostics = new EvaluationDiagnostics(ProjectPath.From(file.Directory), run.Findings);
        return new TemplateExpander(environment, file, run.Probes, diagnostics);
    }
}

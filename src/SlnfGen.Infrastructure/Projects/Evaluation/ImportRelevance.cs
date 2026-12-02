namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Decides whether an import is on the slice before any project is evaluated: always, never, or when its tree of files defines
/// a relevant property.
/// </summary>
internal static class ImportRelevance
{
    /// <summary>
    /// Classifies an import of a file.
    /// </summary>
    /// <param name="import">The import.</param>
    /// <param name="outline">The outline of the file that holds the import.</param>
    /// <param name="run">The run, which knows the trees of the imported files.</param>
    /// <param name="facts">The facts of the imported tree when the answer depends on them, otherwise null.</param>
    /// <returns>True when the import is on the slice whatever the relevant names are; false otherwise.</returns>
    public static bool IsAlwaysRelevant(ImportStatement import, FileOutline outline, EvaluationRun run, out TreeFacts? facts)
    {
        facts = null;
        if (import.Kind is ImportKind.CommonProps or ImportKind.CommonTargets)
        {
            return true;
        }

        if (import.Kind == ImportKind.External)
        {
            return false;
        }

        StaticImport target = outline.TargetOf(import);
        if (target.Kind is StaticImportKind.Dynamic or StaticImportKind.Undecided)
        {
            return true;
        }

        if (target.Kind == StaticImportKind.Nothing)
        {
            return false;
        }

        TreeFacts tree = run.Facts(target.FullPath!);
        if (tree.HasItems || tree.HasOpaqueImport)
        {
            return true;
        }

        facts = tree;
        return false;
    }

    /// <summary>
    /// Tells whether an import is on the slice for a set of relevant names.
    /// </summary>
    /// <param name="import">The import.</param>
    /// <param name="outline">The outline of the file that holds the import.</param>
    /// <param name="run">The run, which knows the trees of the imported files.</param>
    /// <param name="names">The relevant names.</param>
    /// <returns>True when the import can change a reference.</returns>
    public static bool IsRelevant(ImportStatement import, FileOutline outline, EvaluationRun run, RelevantNames names)
    {
        if (IsAlwaysRelevant(import, outline, run, out TreeFacts? facts))
        {
            return true;
        }

        return facts is not null && facts.IsRelevantTo(names);
    }
}

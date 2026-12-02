using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Gathers the facts of the tree of files that a file reaches through imports with static paths. A file that is reached twice,
/// or through a cycle, is counted once.
/// </summary>
/// <param name="run">The run, which parses and outlines each file once.</param>
internal sealed class TreeFactsBuilder(EvaluationRun run)
{
    private readonly List<string> files = [];
    private readonly HashSet<string> seen = new(ImportPaths.Comparer);
    private readonly List<FileOutline> outlines = [];
    private bool hasItems;
    private bool hasOpaqueImport;

    /// <summary>
    /// Gathers the facts of the tree below a file.
    /// </summary>
    /// <param name="root">The full path of the file.</param>
    /// <returns>The facts. A file that cannot be read makes the tree opaque.</returns>
    public TreeFacts Build(string root)
    {
        run.CountTreeGathering();
        Stack<string> pending = new();
        pending.Push(root);
        while (pending.Count > 0)
        {
            string path = pending.Pop();
            if (seen.Add(path))
            {
                Visit(path, pending);
            }
        }

        return new TreeFacts(files, outlines, hasItems, hasOpaqueImport);
    }

    private void Visit(string path, Stack<string> pending)
    {
        files.Add(path);
        Result<FileOutline> read = run.Outline(path);
        if (!read.TryGetValue(out FileOutline? outline))
        {
            hasOpaqueImport = true;
            return;
        }

        hasItems |= outline.Items.Count > 0;
        outlines.Add(outline);
        foreach (OutlineSite site in outline.Imports)
        {
            var import = (ImportStatement)site.Statement;
            AddImport(outline, import, pending);
        }
    }

    private void AddImport(FileOutline outline, ImportStatement import, Stack<string> pending)
    {
        if (import.Kind == ImportKind.External)
        {
            return;
        }

        if (import.Kind != ImportKind.File)
        {
            hasOpaqueImport = true;
            return;
        }

        StaticImport target = outline.TargetOf(import);
        if (target.Kind is StaticImportKind.Dynamic or StaticImportKind.Undecided)
        {
            hasOpaqueImport = true;
        }
        else if (target.Kind == StaticImportKind.File)
        {
            pending.Push(target.FullPath!);
        }
    }
}

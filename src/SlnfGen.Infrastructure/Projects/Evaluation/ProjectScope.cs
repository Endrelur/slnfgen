namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// What one evaluation of a project may read: the relevant names, and the files whose definitions the names account for. An
/// import of any other file is a miss: the evaluation records it and starts again with that file accounted for.
/// </summary>
/// <param name="names">The relevant names of the project.</param>
/// <param name="chainFiles">The files of the project's chain.</param>
/// <param name="extraFiles">The other files that the names account for.</param>
internal sealed class ProjectScope(RelevantNames names, IReadOnlySet<string> chainFiles, IReadOnlySet<string> extraFiles)
{
    /// <summary>
    /// Gets the relevant names of the project.
    /// </summary>
    public RelevantNames Names => names;

    /// <summary>
    /// Gets the files that the evaluation reached but that the names do not account for.
    /// </summary>
    public List<string> Misses { get; } = [];

    /// <summary>
    /// Tells whether the names account for a file.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>True when the file is in the chain or among the other files.</returns>
    public bool Contains(string fullPath)
    {
        return chainFiles.Contains(fullPath) || extraFiles.Contains(fullPath);
    }

    /// <summary>
    /// Makes a scope with the same names and files and no misses, for a further evaluation of the project.
    /// </summary>
    /// <returns>The scope.</returns>
    public ProjectScope Again()
    {
        return new ProjectScope(names, chainFiles, extraFiles);
    }

    /// <summary>
    /// Makes the scope of a project.
    /// </summary>
    /// <param name="chain">The relevance of the project's chain.</param>
    /// <param name="body">The outline of the project file.</param>
    /// <param name="reached">The files outside the chain that earlier evaluations of the project reached.</param>
    /// <param name="run">The run.</param>
    /// <param name="globals">The names of the global properties.</param>
    /// <returns>The scope.</returns>
    public static ProjectScope Of(
        ChainRelevance chain,
        FileOutline body,
        IReadOnlyList<string> reached,
        EvaluationRun run,
        GlobalNames globals)
    {
        List<FileOutline> extras = [body];
        HashSet<string> extraFiles = new(ImportPaths.Comparer);
        foreach (OutlineSite site in body.Imports)
        {
            StaticImport target = body.TargetOf((ImportStatement)site.Statement);
            if (target.Kind == StaticImportKind.File)
            {
                AddTree(target.FullPath!, chain, run, extraFiles, extras);
            }
        }

        foreach (string file in reached)
        {
            AddTree(file, chain, run, extraFiles, extras);
        }

        RelevantNames names = run.AllPropertyNames is { } all
            ? new RelevantNames(new HashSet<string>(all, StringComparer.OrdinalIgnoreCase), allItemLists: true)
            : new ProjectRelevance(chain, extras, run, globals).Names();
        return new ProjectScope(names, chain.Files, extraFiles);
    }

    private static void AddTree(
        string root,
        ChainRelevance chain,
        EvaluationRun run,
        HashSet<string> extraFiles,
        List<FileOutline> extras)
    {
        foreach (string file in run.Facts(root).Files)
        {
            if (!chain.Files.Contains(file) && extraFiles.Add(file) && run.Outline(file).TryGetValue(out FileOutline? outline))
            {
                extras.Add(outline);
            }
        }
    }
}

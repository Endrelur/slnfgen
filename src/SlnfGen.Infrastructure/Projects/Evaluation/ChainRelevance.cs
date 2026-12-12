namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The relevance of the files that the projects of one folder import through their Directory.Build files: the names that can
/// change a reference whatever the project body says, and, for any other name, what its definitions in these files read. It is
/// made once per run for each pair of Directory.Build files, so that each project only adds what its own body brings.
/// </summary>
/// <param name="id">A number that tells chains of the run apart.</param>
/// <param name="outlines">The outlines of every file of the chain.</param>
/// <param name="files">The full paths of every file of the chain, also those that cannot be read.</param>
/// <param name="run">The run, which parses the texts and knows the trees of the imported files.</param>
internal sealed class ChainRelevance(int id, IReadOnlyList<FileOutline> outlines, IReadOnlySet<string> files, EvaluationRun run)
{
    private static readonly string[] AlwaysRelevant =
    [
        "ImportDirectoryBuildProps",
        "ImportDirectoryBuildTargets",
        "DirectoryBuildPropsPath",
        "DirectoryBuildTargetsPath",
    ];

    private readonly List<(OutlineSite Site, TreeFacts Facts)> conditionalImports = [];

    /// <summary>
    /// Gets the number that tells chains of the run apart.
    /// </summary>
    public int Id => id;

    /// <summary>
    /// Gets the full paths of the files of the chain, also those that cannot be read.
    /// </summary>
    public IReadOnlySet<string> Files { get; } = FilesOf(outlines, files);

    /// <summary>
    /// Gets the names that are relevant for every project of the chain.
    /// </summary>
    public RelevantNames Names { get; private set; } = new(new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Makes the relevance of a chain from the outlines of its files.
    /// </summary>
    /// <param name="id">A number that tells chains of the run apart.</param>
    /// <param name="outlines">The outlines of every file of the chain.</param>
    /// <param name="files">The full paths of every file of the chain, also those that cannot be read.</param>
    /// <param name="run">The run.</param>
    /// <param name="globals">The names of the global properties.</param>
    /// <returns>The relevance, with its names closed.</returns>
    public static ChainRelevance Build(
        int id,
        IReadOnlyList<FileOutline> outlines,
        IReadOnlySet<string> files,
        EvaluationRun run,
        GlobalNames globals)
    {
        ChainRelevance chain = new(id, outlines, files, run);
        chain.Close(globals);
        return chain;
    }

    /// <summary>
    /// Adds what the chain's definitions of a name read, with the conditions around them, and the conditions of the imports
    /// whose files define the name. The items of a list are the definitions of its closure name.
    /// </summary>
    /// <param name="name">The property name, or the closure name of an item list, that became relevant.</param>
    /// <param name="closure">The closure that receives the names.</param>
    public void AddReadsOf(string name, NameClosure closure)
    {
        bool isList = ItemListNames.IsListName(name);
        foreach (FileOutline outline in outlines)
        {
            IReadOnlyDictionary<string, List<OutlineSite>> definitions = isList ? outline.NamedItems : outline.Definitions;
            if (definitions.TryGetValue(name, out List<OutlineSite>? sites))
            {
                foreach (OutlineSite site in sites)
                {
                    closure.AddAll(site.ReadsIn(run.Expressions));
                }
            }
        }

        foreach ((OutlineSite site, TreeFacts facts) in conditionalImports)
        {
            if (facts.Defines(name))
            {
                closure.AddAll(site.ReadsIn(run.Expressions));
            }
        }
    }

    private void Close(GlobalNames globals)
    {
        NameClosure closure = new(known: null, globals);
        closure.AddAll(AlwaysRelevant);
        foreach (FileOutline outline in outlines)
        {
            AddSeeds(outline, closure);
        }

        while (closure.TryTake(out string name))
        {
            AddReadsOf(name, closure);
        }

        Names = new RelevantNames(closure.Added);
    }

    private void AddSeeds(FileOutline outline, NameClosure closure)
    {
        foreach (OutlineSite item in outline.Items)
        {
            closure.AddAll(item.ReadsIn(run.Expressions));
        }

        foreach (OutlineSite site in outline.Imports)
        {
            var import = (ImportStatement)site.Statement;
            if (ImportRelevance.IsAlwaysRelevant(import, outline, run, out TreeFacts? facts))
            {
                closure.AddAll(site.ReadsIn(run.Expressions));
            }
            else if (facts is not null)
            {
                conditionalImports.Add((site, facts));
            }
        }
    }

    private static HashSet<string> FilesOf(IReadOnlyList<FileOutline> outlines, IReadOnlySet<string> treeFiles)
    {
        HashSet<string> all = new(treeFiles, ImportPaths.Comparer);
        foreach (FileOutline outline in outlines)
        {
            all.Add(outline.File.FullPath);
        }

        return all;
    }
}

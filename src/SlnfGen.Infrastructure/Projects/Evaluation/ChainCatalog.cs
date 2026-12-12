using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds the relevance of each chain of Directory.Build files of a run, made once for the first project that needs it, and
/// one shared instance of each set of relevant names, so that projects with the same set share their slices.
/// </summary>
internal sealed class ChainCatalog
{
    private readonly ConcurrentDictionary<ChainKey, Lazy<ChainRelevance>> chains = new();
    private readonly ConcurrentDictionary<string, RelevantNames> interned = new(StringComparer.Ordinal);
    private int chainCount;

    /// <summary>
    /// Gets the number of chains that were made in this run.
    /// </summary>
    public int Count => Volatile.Read(ref chainCount);

    /// <summary>
    /// Gets the relevance of a chain.
    /// </summary>
    /// <param name="key">The Directory.Build files of the chain and the names of the global properties.</param>
    /// <param name="run">The run.</param>
    /// <returns>The relevance, made on the first request.</returns>
    public ChainRelevance For(ChainKey key, EvaluationRun run)
    {
        Lazy<ChainRelevance> entry = chains.GetOrAdd(
            key,
            chainKey => new Lazy<ChainRelevance>(() => Build(chainKey, run), LazyThreadSafetyMode.ExecutionAndPublication));
        return entry.Value;
    }

    /// <summary>
    /// Gets the shared set of the chain's names and some added names.
    /// </summary>
    /// <param name="chain">The chain.</param>
    /// <param name="added">The names that a project adds.</param>
    /// <returns>The same instance for every project of the chain that adds the same names.</returns>
    public RelevantNames Intern(ChainRelevance chain, IReadOnlySet<string> added)
    {
        string[] sorted = [.. added];
        Array.Sort(sorted, StringComparer.OrdinalIgnoreCase);
        string key = $"{chain.Id}|{string.Join(';', sorted).ToUpperInvariant()}";
        return interned.GetOrAdd(key, _ => chain.Names.With(added));
    }

    private ChainRelevance Build(ChainKey key, EvaluationRun run)
    {
        int id = Interlocked.Increment(ref chainCount);
        List<FileOutline> outlines = [];
        HashSet<string> files = new(ImportPaths.Comparer);
        foreach (string? root in (string?[])[key.PropsPath, key.TargetsPath])
        {
            if (root is not null)
            {
                AddTree(root, run, files, outlines);
            }
        }

        return ChainRelevance.Build(id, outlines, files, run, key.Globals);
    }

    /// <summary>
    /// Adds the files of a tree. A file that cannot be read belongs to the chain too, so that reaching it does not restart
    /// the evaluation of each project: it has no definitions, and the evaluation reports it where it is imported.
    /// </summary>
    private static void AddTree(string root, EvaluationRun run, HashSet<string> files, List<FileOutline> outlines)
    {
        foreach (string file in run.Facts(root).Files)
        {
            if (files.Add(file) && run.Outline(file).TryGetValue(out FileOutline? outline))
            {
                outlines.Add(outline);
            }
        }
    }
}

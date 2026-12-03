namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Adds to the relevance of a chain what one project brings: the items, definitions and imports of its body, and of the files
/// it imports that are not in the chain. Most bodies add no name, and then the project shares the chain's names and slices.
/// </summary>
/// <param name="chain">The relevance of the project's Directory.Build files.</param>
/// <param name="extras">The outlines of the project body and of the files it imports that are not in the chain.</param>
/// <param name="run">The run.</param>
/// <param name="globals">The names of the global properties.</param>
internal sealed class ProjectRelevance(
    ChainRelevance chain,
    IReadOnlyList<FileOutline> extras,
    EvaluationRun run,
    GlobalNames globals)
{
    private readonly NameClosure closure = new(chain.Names, globals);
    private List<(OutlineSite Site, TreeFacts Facts)>? waitingImports;

    /// <summary>
    /// Decides the relevant names of a project.
    /// </summary>
    /// <returns>The chain's names when the project adds none, otherwise a shared set that holds the added names.</returns>
    public RelevantNames Names()
    {
        foreach (FileOutline outline in extras)
        {
            AddSeeds(outline);
        }

        WakeImports();
        while (closure.TryTake(out string name))
        {
            chain.AddReadsOf(name, closure);
            AddDefinitionsOf(name);
            WakeImports();
        }

        return closure.Added.Count == 0 ? chain.Names : run.Chains.Intern(chain, closure.Added);
    }

    private void AddSeeds(FileOutline outline)
    {
        foreach (OutlineSite item in outline.Items)
        {
            closure.AddAll(item.ReadsIn(run.Expressions));
        }

        foreach (OutlineSite definition in outline.DefinitionSites)
        {
            if (chain.Names.Contains(NameOf(definition)))
            {
                closure.AddAll(definition.ReadsIn(run.Expressions));
            }
        }

        if (chain.Names.HasItemLists)
        {
            // A list that the chain reads, such as one that an imported targets file includes, is declared in the body.
            foreach ((string name, List<OutlineSite> sites) in outline.NamedItems)
            {
                if (chain.Names.Contains(name))
                {
                    AddReadsOf(sites);
                }
            }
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
                waitingImports ??= [];
                waitingImports.Add((site, facts));
            }
        }
    }

    private void AddDefinitionsOf(string name)
    {
        if (ItemListNames.IsListName(name))
        {
            foreach (FileOutline outline in extras)
            {
                if (outline.NamedItems.TryGetValue(name, out List<OutlineSite>? sites))
                {
                    AddReadsOf(sites);
                }
            }

            return;
        }

        // The body and the files it imports have a few dozen definitions, so a scan costs less than an index per project.
        foreach (FileOutline outline in extras)
        {
            foreach (OutlineSite definition in outline.DefinitionSites)
            {
                if (string.Equals(NameOf(definition), name, StringComparison.OrdinalIgnoreCase))
                {
                    closure.AddAll(definition.ReadsIn(run.Expressions));
                }
            }
        }
    }

    private void AddReadsOf(List<OutlineSite> sites)
    {
        foreach (OutlineSite site in sites)
        {
            closure.AddAll(site.ReadsIn(run.Expressions));
        }
    }

    private static string NameOf(OutlineSite definition)
    {
        return ((PropertyStatement)definition.Statement).Name;
    }

    private void WakeImports()
    {
        if (waitingImports is null)
        {
            return;
        }

        for (int index = waitingImports.Count - 1; index >= 0; index--)
        {
            (OutlineSite site, TreeFacts facts) = waitingImports[index];
            if (DefinesRelevantName(facts))
            {
                closure.AddAll(site.ReadsIn(run.Expressions));
                waitingImports.RemoveAt(index);
            }
        }
    }

    private bool DefinesRelevantName(TreeFacts facts)
    {
        return facts.DefinesAny(closure);
    }
}

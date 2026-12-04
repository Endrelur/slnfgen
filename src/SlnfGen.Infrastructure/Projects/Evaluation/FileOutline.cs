namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The facts of one parsed file that decide its slice: where each property is defined, its ProjectReference items, and its
/// imports, each with the conditions around it. It is made once per file and run, or once per project for a project body.
/// </summary>
/// <param name="file">The file that the outline describes.</param>
/// <param name="run">The run, which decides the static import paths.</param>
internal sealed class FileOutline(SourceFile file, EvaluationRun run)
{
    private static readonly Dictionary<string, List<OutlineSite>> NoNamedItems = new(StringComparer.OrdinalIgnoreCase);

    private readonly List<OutlineSite> definitionSites = [];
    private Dictionary<string, List<OutlineSite>>? definitions;
    private readonly List<OutlineSite> items = [];
    private readonly List<OutlineSite> imports = [];
    private readonly Dictionary<Statement, StaticImport> targets = new(ReferenceEqualityComparer.Instance);
    private IReadOnlyList<Statement> body = [];
    private bool hasNamedItems;
    private Dictionary<string, List<OutlineSite>>? namedItems;
    private string[]? listsReadByReferences;

    /// <summary>
    /// Gets the file that the outline describes.
    /// </summary>
    public SourceFile File => file;

    /// <summary>
    /// Gets the definitions of each property name, in document order.
    /// </summary>
    public IReadOnlyDictionary<string, List<OutlineSite>> Definitions => Volatile.Read(ref definitions) ?? IndexDefinitions();

    /// <summary>
    /// Gets the property definitions in document order. A project body is read through this list only, so its outline does
    /// not build an index that one evaluation would use once.
    /// </summary>
    public IReadOnlyList<OutlineSite> DefinitionSites => definitionSites;

    /// <summary>
    /// Gets the ProjectReference items, in document order.
    /// </summary>
    public IReadOnlyList<OutlineSite> Items => items;

    /// <summary>
    /// Gets the imports, in document order.
    /// </summary>
    public IReadOnlyList<OutlineSite> Imports => imports;

    /// <summary>
    /// Gets the items of named lists by the closure name of their list, in document order. The index is made on the first
    /// request, which only a project that reads an item list makes.
    /// </summary>
    public IReadOnlyDictionary<string, List<OutlineSite>> NamedItems =>
        hasNamedItems ? Volatile.Read(ref namedItems) ?? IndexNamedItems() : NoNamedItems;

    /// <summary>
    /// Gets the names of the item lists that the ProjectReference items of the file include or exclude, under any condition.
    /// They are found once per run, so an evaluation looks them up per file instead of walking every item.
    /// </summary>
    public IReadOnlyList<string> ListsReadByReferences => Volatile.Read(ref listsReadByReferences) ?? IndexListsReadByReferences();

    /// <summary>
    /// Makes the outline of a parsed file.
    /// </summary>
    /// <param name="statements">The statements of the file.</param>
    /// <param name="file">The file.</param>
    /// <param name="run">The run, which decides the static import paths.</param>
    /// <returns>The outline.</returns>
    public static FileOutline Of(IReadOnlyList<Statement> statements, SourceFile file, EvaluationRun run)
    {
        FileOutline outline = new(file, run);
        outline.body = statements;
        outline.Add(statements, []);
        return outline;
    }

    /// <summary>
    /// Gets what an import of the file leads to, as decided from the file alone.
    /// </summary>
    /// <param name="import">An import statement of this file.</param>
    /// <returns>The outcome. An import that is not of kind File, or not of this file, is dynamic.</returns>
    public StaticImport TargetOf(ImportStatement import)
    {
        return targets.TryGetValue(import, out StaticImport? target) ? target : StaticImport.Dynamic;
    }

    private void Add(IReadOnlyList<Statement> statements, IReadOnlyList<string> trail)
    {
        foreach (Statement statement in statements)
        {
            switch (statement)
            {
                case PropertyStatement property:
                    AddDefinition(property, trail);
                    break;
                case ItemStatement { ItemName: null }:
                    items.Add(new OutlineSite(statement, trail));
                    break;
                case ItemStatement:
                    hasNamedItems = true;
                    break;
                case ImportStatement import:
                    AddImport(import, trail);
                    break;
                case BlockStatement block:
                    Add(block.Body, Extended(trail, block.ConditionText));
                    break;
                case ChooseStatement choose:
                    AddChoose(choose, trail);
                    break;
            }
        }
    }

    private void AddDefinition(PropertyStatement property, IReadOnlyList<string> trail)
    {
        definitionSites.Add(new OutlineSite(property, trail));
    }

    private Dictionary<string, List<OutlineSite>> IndexDefinitions()
    {
        // The outline of an imported file is shared by the projects of a run; two threads may build the index at once, and
        // both build the same index, so the first one published is kept.
        Dictionary<string, List<OutlineSite>> index = new(StringComparer.OrdinalIgnoreCase);
        foreach (OutlineSite site in definitionSites)
        {
            string name = ((PropertyStatement)site.Statement).Name;
            if (!index.TryGetValue(name, out List<OutlineSite>? sites))
            {
                sites = [];
                index.Add(name, sites);
            }

            sites.Add(site);
        }

        return Interlocked.CompareExchange(ref definitions, index, comparand: null) ?? index;
    }

    /// <summary>
    /// Gets the items of the lists that a set of names holds, in document order, without an index: a project body is read by
    /// one project only, so an index of it would be made for one use.
    /// </summary>
    /// <param name="names">The relevant names.</param>
    /// <returns>The items, with the conditions around each.</returns>
    public IReadOnlyList<OutlineSite> NamedItemsReadBy(IPropertyNameSet names)
    {
        if (!hasNamedItems)
        {
            return [];
        }

        List<OutlineSite> found = [];
        AddNamedItemsReadBy(body, names, [], found);
        return found;
    }

    private static void AddNamedItemsReadBy(IReadOnlyList<Statement> statements, IPropertyNameSet names, List<string> trail, List<OutlineSite> found)
    {
        // An indexed loop, because a foreach over the interface allocates an enumerator per call.
        for (int index = 0; index < statements.Count; index++)
        {
            switch (statements[index])
            {
                case ItemStatement { ItemName: not null } item when names.ContainsList(item.ItemName):
                    found.Add(new OutlineSite(item, [.. trail]));
                    break;
                case BlockStatement block:
                    AddBlockItemsReadBy(block, names, trail, found);
                    break;
                case ChooseStatement choose:
                    AddChooseItemsReadBy(choose, names, trail, found);
                    break;
            }
        }
    }

    private static void AddBlockItemsReadBy(BlockStatement block, IPropertyNameSet names, List<string> trail, List<OutlineSite> found)
    {
        int count = trail.Count;
        if (block.ConditionText is not null)
        {
            trail.Add(block.ConditionText);
        }

        AddNamedItemsReadBy(block.Body, names, trail, found);
        trail.RemoveRange(count, trail.Count - count);
    }

    private static void AddChooseItemsReadBy(ChooseStatement choose, IPropertyNameSet names, List<string> trail, List<OutlineSite> found)
    {
        // As in the index: every branch carries the conditions of all the branches.
        int count = trail.Count;
        foreach (Branch when in choose.Whens)
        {
            if (when.ConditionText is not null)
            {
                trail.Add(when.ConditionText);
            }
        }

        foreach (Branch when in choose.Whens)
        {
            AddNamedItemsReadBy(when.Body, names, trail, found);
        }

        AddNamedItemsReadBy(choose.Otherwise ?? [], names, trail, found);
        trail.RemoveRange(count, trail.Count - count);
    }

    private string[] IndexListsReadByReferences()
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (OutlineSite site in items)
        {
            ItemListNames.AddReadsOfReference((ItemStatement)site.Statement, names);
        }

        string[] found = [.. names];
        return Interlocked.CompareExchange(ref listsReadByReferences, found, comparand: null) ?? found;
    }

    private Dictionary<string, List<OutlineSite>> IndexNamedItems()
    {
        // Shared by the projects of a run, as the definitions are; two threads may build the same index, and one is kept.
        Dictionary<string, List<OutlineSite>> index = new(StringComparer.OrdinalIgnoreCase);
        AddNamedItems(body, [], index);
        return Interlocked.CompareExchange(ref namedItems, index, comparand: null) ?? index;
    }

    private static void AddNamedItems(IReadOnlyList<Statement> statements, IReadOnlyList<string> trail, Dictionary<string, List<OutlineSite>> index)
    {
        foreach (Statement statement in statements)
        {
            switch (statement)
            {
                case ItemStatement { ItemName: not null } item:
                    string key = ItemListNames.ListNamePrefix + item.ItemName;
                    if (!index.TryGetValue(key, out List<OutlineSite>? sites))
                    {
                        sites = [];
                        index.Add(key, sites);
                    }

                    sites.Add(new OutlineSite(item, trail));
                    break;
                case BlockStatement block:
                    AddNamedItems(block.Body, Extended(trail, block.ConditionText), index);
                    break;
                case ChooseStatement choose:
                    IReadOnlyList<string> branchTrail = [.. trail, .. choose.Whens.Select(when => when.ConditionText).OfType<string>()];
                    foreach (Branch when in choose.Whens)
                    {
                        AddNamedItems(when.Body, branchTrail, index);
                    }

                    AddNamedItems(choose.Otherwise ?? [], branchTrail, index);
                    break;
            }
        }
    }

    private void AddImport(ImportStatement import, IReadOnlyList<string> trail)
    {
        imports.Add(new OutlineSite(import, trail));
        if (import.Kind == ImportKind.File)
        {
            targets[import] = ImportTargets.Resolve(import, file, run);
        }
    }

    private void AddChoose(ChooseStatement choose, IReadOnlyList<string> trail)
    {
        List<string> branchTrail = [.. trail];
        foreach (Branch when in choose.Whens)
        {
            if (when.ConditionText is not null)
            {
                branchTrail.Add(when.ConditionText);
            }
        }

        foreach (Branch when in choose.Whens)
        {
            Add(when.Body, branchTrail);
        }

        if (choose.Otherwise is not null)
        {
            Add(choose.Otherwise, branchTrail);
        }
    }

    private static IReadOnlyList<string> Extended(IReadOnlyList<string> trail, string? condition)
    {
        return condition is null ? trail : [.. trail, condition];
    }
}

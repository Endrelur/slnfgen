namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The facts of one parsed file that decide its slice: where each property is defined, its ProjectReference items, and its
/// imports, each with the conditions around it. It is made once per file and run, or once per project for a project body.
/// </summary>
/// <param name="file">The file that the outline describes.</param>
/// <param name="run">The run, which decides the static import paths.</param>
internal sealed class FileOutline(SourceFile file, EvaluationRun run)
{
    private readonly List<OutlineSite> definitionSites = [];
    private Dictionary<string, List<OutlineSite>>? definitions;
    private readonly List<OutlineSite> items = [];
    private readonly List<OutlineSite> imports = [];
    private readonly Dictionary<Statement, StaticImport> targets = new(ReferenceEqualityComparer.Instance);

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
    /// Makes the outline of a parsed file.
    /// </summary>
    /// <param name="statements">The statements of the file.</param>
    /// <param name="file">The file.</param>
    /// <param name="run">The run, which decides the static import paths.</param>
    /// <returns>The outline.</returns>
    public static FileOutline Of(IReadOnlyList<Statement> statements, SourceFile file, EvaluationRun run)
    {
        FileOutline outline = new(file, run);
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

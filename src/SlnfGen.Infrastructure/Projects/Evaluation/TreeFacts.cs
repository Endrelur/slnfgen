namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// What a file and the files it imports through static paths hold, as far as the slice needs to know: whether they hold a
/// ProjectReference, whether they hold an import that cannot be followed before evaluation, and which properties they define.
/// An import of such a tree is on the slice when the tree can change a reference.
/// </summary>
/// <param name="Files">The full paths of the files of the tree, the root first, including a file that cannot be read.</param>
/// <param name="Outlines">The outlines of the files of the tree that could be read.</param>
/// <param name="HasItems">True when a file of the tree holds a ProjectReference item.</param>
/// <param name="HasOpaqueImport">True when the tree has an import whose file is decided per project, cannot be decided, cannot
/// be read, or is a Directory.Build import.</param>
internal sealed record TreeFacts(
    IReadOnlyList<string> Files,
    IReadOnlyList<FileOutline> Outlines,
    bool HasItems,
    bool HasOpaqueImport)
{
    private HashSet<string>? declaredLists;

    /// <summary>
    /// Tells whether a file of the tree defines a property, or declares an item of a list for the closure name of a list.
    /// </summary>
    /// <param name="name">The property name, or the closure name of an item list.</param>
    /// <returns>True when a file of the tree defines the name.</returns>
    public bool Defines(string name)
    {
        bool isList = ItemListNames.IsListName(name);
        // An indexed loop, because a foreach over the interface allocates an enumerator per call.
        for (int index = 0; index < Outlines.Count; index++)
        {
            FileOutline outline = Outlines[index];
            if (isList ? outline.NamedItems.ContainsKey(name) : outline.Definitions.ContainsKey(name))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Tells whether a file of the tree defines one of some names.
    /// </summary>
    /// <param name="names">The names.</param>
    /// <returns>True when a file of the tree defines such a name.</returns>
    public bool DefinesAny(IPropertyNameSet names)
    {
        for (int index = 0; index < Outlines.Count; index++)
        {
            foreach (string name in Outlines[index].Definitions.Keys)
            {
                if (names.Contains(name))
                {
                    return true;
                }
            }
        }

        return names.HasItemLists && DeclaresAnyList(names);
    }

    private bool DeclaresAnyList(IPropertyNameSet names)
    {
        // The check runs for every waiting import each time the closure grows, so the declared lists of the tree are
        // gathered once, and the set walks its own few lists against them.
        HashSet<string>? declared = Volatile.Read(ref declaredLists);
        if (declared is null)
        {
            declared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int index = 0; index < Outlines.Count; index++)
            {
                foreach (string name in Outlines[index].NamedItems.Keys)
                {
                    declared.Add(name[1..]);
                }
            }

            Volatile.Write(ref declaredLists, declared);
        }

        return names.ContainsAnyList(declared);
    }

    /// <summary>
    /// Tells whether the tree can change a reference of a project whose relevant names are given.
    /// </summary>
    /// <param name="names">The relevant names.</param>
    /// <returns>True when the tree holds an item or an opaque import, or defines a relevant name.</returns>
    public bool IsRelevantTo(RelevantNames names)
    {
        return HasItems || HasOpaqueImport || DefinesAny(names);
    }
}

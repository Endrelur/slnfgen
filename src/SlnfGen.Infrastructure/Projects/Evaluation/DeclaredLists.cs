namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Tells whether the files of an evaluation declare an item of some lists. Each file's outline indexes its named items once
/// per run, so the check costs a lookup per file rather than a walk of every item: shared files such as a props file of
/// package versions hold hundreds of items and are part of every evaluation of a repository.
/// </summary>
internal static class DeclaredLists
{
    /// <summary>
    /// Tells whether a file of the evaluation declares an item of one of the lists, under any condition.
    /// </summary>
    /// <param name="items">The deferred item statements of one evaluation.</param>
    /// <param name="lists">The names of the lists, compared without case.</param>
    /// <param name="state">The state of the evaluation, which gives the outline of a file.</param>
    /// <returns>True when a file includes an item in one of the lists, or when a file has no outline.</returns>
    public static bool AnyOf(IReadOnlyList<DeferredItem> items, HashSet<string> lists, ProjectState state)
    {
        string[] closureNames = [.. lists.Select(static list => ItemListNames.ListNamePrefix + list)];
        SourceFile? checkedFile = null;
        for (int index = 0; index < items.Count; index++)
        {
            SourceFile file = items[index].File;
            if (ReferenceEquals(file, checkedFile))
            {
                continue;
            }

            checkedFile = file;
            if (Declares(state.OutlineOf(file), closureNames))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Declares(FileOutline? outline, string[] closureNames)
    {
        // A file without an outline is not known, so the full walk of the lists decides.
        if (outline is null)
        {
            return true;
        }

        foreach (string name in closureNames)
        {
            if (outline.NamedItems.TryGetValue(name, out List<OutlineSite>? sites) && AnyInclude(sites))
            {
                return true;
            }
        }

        return false;
    }

    private static bool AnyInclude(List<OutlineSite> sites)
    {
        // A Remove alone, such as a shared targets file that empties the list it read, adds nothing to an empty list.
        foreach (OutlineSite site in sites)
        {
            if (site.Statement is ItemStatement { Action: ItemAction.Include })
            {
                return true;
            }
        }

        return false;
    }
}

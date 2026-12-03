using System.Runtime.CompilerServices;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Tells whether the item statements of an evaluation declare an item of some lists. The names that a top-level statement
/// declares are found once per statement, because shared files such as a props file of package versions hold hundreds of
/// items and are part of every evaluation of a repository.
/// </summary>
internal static class DeclaredLists
{
    private static readonly ConditionalWeakTable<Statement, string[]> Names = new();

    /// <summary>
    /// Tells whether an item of one of the lists is declared, under any condition.
    /// </summary>
    /// <param name="items">The deferred item statements of one evaluation.</param>
    /// <param name="lists">The names of the lists, compared without case.</param>
    /// <returns>True when a statement declares an item of one of the lists.</returns>
    public static bool AnyOf(IReadOnlyList<DeferredItem> items, HashSet<string> lists)
    {
        for (int index = 0; index < items.Count; index++)
        {
            foreach (string name in Names.GetValue(items[index].Statement, static statement => NamesIn(statement)))
            {
                if (lists.Contains(name))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string[] NamesIn(Statement statement)
    {
        HashSet<string> found = new(StringComparer.OrdinalIgnoreCase);
        Add(statement, found);
        return [.. found];
    }

    private static void Add(Statement statement, HashSet<string> found)
    {
        switch (statement)
        {
            case ItemStatement { ItemName: { } name }:
                found.Add(name);
                break;
            case BlockStatement block:
                AddAll(block.Body, found);
                break;
            case ChooseStatement choose:
                foreach (Branch when in choose.Whens)
                {
                    AddAll(when.Body, found);
                }

                AddAll(choose.Otherwise ?? [], found);
                break;
        }
    }

    private static void AddAll(IReadOnlyList<Statement> statements, HashSet<string> found)
    {
        foreach (Statement statement in statements)
        {
            Add(statement, found);
        }
    }
}

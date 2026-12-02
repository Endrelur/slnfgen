namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Finds the item lists that Exclude attributes read, written as <c>@(Name)</c>, in the statements of one evaluation.
/// </summary>
internal static class ItemListNames
{
    /// <summary>
    /// The text that starts a reference to an item list.
    /// </summary>
    public const string ReferencePrefix = "@(";

    /// <summary>
    /// Collects the names of the item lists that the Exclude attributes of the ProjectReference items read.
    /// </summary>
    /// <param name="items">The deferred item statements of one evaluation.</param>
    /// <returns>The names, compared without case.</returns>
    public static HashSet<string> Of(IReadOnlyList<DeferredItem> items)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (DeferredItem deferred in items)
        {
            Collect(deferred.Statement, names);
        }

        return names;
    }

    /// <summary>
    /// Tells whether a text is exactly one reference to an item list, such as <c>@(Name)</c>.
    /// </summary>
    /// <param name="text">The trimmed text of one Exclude part.</param>
    /// <param name="listName">The name of the list, or an empty string when the text is not a list reference.</param>
    /// <returns>True when the text is one list reference.</returns>
    public static bool TryParseReference(string text, out string listName)
    {
        listName = string.Empty;
        if (!text.StartsWith(ReferencePrefix, StringComparison.Ordinal) || !text.EndsWith(')'))
        {
            return false;
        }

        string inside = text[ReferencePrefix.Length..^1].Trim();
        if (inside.Length == 0 || inside.IndexOfAny(['(', ')', ',', '-']) >= 0)
        {
            return false;
        }

        listName = inside;
        return true;
    }

    private static void Collect(Statement statement, HashSet<string> names)
    {
        switch (statement)
        {
            case ItemStatement { ItemName: null, ExcludeText: not null } item:
                AddNamesOf(item.ExcludeText, names);
                break;
            case BlockStatement block:
                foreach (Statement child in block.Body)
                {
                    Collect(child, names);
                }

                break;
            case ChooseStatement choose:
                CollectChoose(choose, names);
                break;
        }
    }

    private static void CollectChoose(ChooseStatement choose, HashSet<string> names)
    {
        foreach (Branch when in choose.Whens)
        {
            foreach (Statement child in when.Body)
            {
                Collect(child, names);
            }
        }

        foreach (Statement child in choose.Otherwise ?? [])
        {
            Collect(child, names);
        }
    }

    private static void AddNamesOf(string excludeText, HashSet<string> names)
    {
        int start = excludeText.IndexOf(ReferencePrefix, StringComparison.Ordinal);
        while (start >= 0)
        {
            int end = excludeText.IndexOf(')', start);
            if (end < 0)
            {
                return;
            }

            names.Add(excludeText[(start + ReferencePrefix.Length)..end].Trim());
            start = excludeText.IndexOf(ReferencePrefix, end, StringComparison.Ordinal);
        }
    }
}

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Finds the named item lists, written as <c>@(Name)</c>, that can change an edge: those that a ProjectReference includes or
/// excludes, and the lists that such a list reads in turn.
/// </summary>
internal static class ItemListNames
{
    /// <summary>
    /// The text that starts a reference to an item list.
    /// </summary>
    public const string ReferencePrefix = "@(";

    /// <summary>
    /// The first character of the name under which the relevance closure carries a list. No property name can start with it,
    /// because it is not allowed at the start of an XML element name.
    /// </summary>
    public const char ListNamePrefix = '@';

    private const string ProjectReferenceList = "ProjectReference";

    /// <summary>
    /// Collects the names of the item lists that the ProjectReference items read, with the lists that those lists read.
    /// </summary>
    /// <param name="items">The deferred item statements of one evaluation.</param>
    /// <param name="state">The state of the evaluation, which gives the outline of a file.</param>
    /// <returns>The names, compared without case.</returns>
    public static HashSet<string> Of(IReadOnlyList<DeferredItem> items, ProjectState state)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        AddReadsOfFiles(items, names, state);

        // Most projects read no list, so the items of named lists are looked at only when a reference reads one.
        if (names.Count == 0)
        {
            return names;
        }

        // A list that no item of the evaluation declares is empty, so a project that only imports a reader of a list (each
        // project of a repository whose shared targets read one) needs no list pass. A list that a closed list reads is
        // declared by a reader whose own list is read, so this check before the closure is enough. The items that read a list
        // are gathered only for a project that declares one.
        if (!DeclaredLists.AnyOf(items, names, state))
        {
            names.Clear();
            return names;
        }

        List<ItemStatement> readers = [];
        for (int index = 0; index < items.Count; index++)
        {
            Collect(items[index].Statement, names, readers);
        }

        Close(names, readers);
        return names;
    }

    /// <summary>
    /// Adds the lists that an Include or the Exclude of a ProjectReference reads. A Remove of a reference does not read lists
    /// (it is not decided when it names one), so only an Include does.
    /// </summary>
    /// <param name="reference">The ProjectReference item.</param>
    /// <param name="names">The set that receives the names.</param>
    public static void AddReadsOfReference(ItemStatement reference, HashSet<string> names)
    {
        AddNamesOf(reference.Action == ItemAction.Include ? reference.ValueText : null, names);
        AddNamesOf(reference.ExcludeText, names);
    }

    private static void AddReadsOfFiles(IReadOnlyList<DeferredItem> items, HashSet<string> names, ProjectState state)
    {
        // The lists that each file's references read are found once per run; the names are a superset of those the slice
        // reads, which only lets a list pass start: the pass still applies a list only when a reference reads it.
        SourceFile? lastFile = null;
        for (int index = 0; index < items.Count; index++)
        {
            SourceFile file = items[index].File;
            if (ReferenceEquals(file, lastFile))
            {
                continue;
            }

            lastFile = file;
            FileOutline? outline = state.OutlineOf(file);
            if (outline is null)
            {
                Collect(items[index].Statement, names, readers: null);
                lastFile = null;
                continue;
            }

            foreach (string name in outline.ListsReadByReferences)
            {
                names.Add(name);
            }
        }
    }

    /// <summary>
    /// Tells whether a text is exactly one reference to an item list, such as <c>@(Name)</c>.
    /// </summary>
    /// <param name="text">The trimmed text of one part.</param>
    /// <param name="listName">The name of the list, or an empty string when the text is not a list reference.</param>
    /// <returns>True when the text is one list reference.</returns>
    public static bool TryParseReference(string text, out string listName)
    {
        listName = string.Empty;
        if (!text.StartsWith(ReferencePrefix, StringComparison.Ordinal) || !text.EndsWith(')'))
        {
            return false;
        }

        ReadOnlySpan<char> inside = text.AsSpan(ReferencePrefix.Length, text.Length - ReferencePrefix.Length - 1).Trim();
        if (inside.Length == 0)
        {
            return false;
        }

        foreach (char character in inside)
        {
            if (!IsNameCharacter(character))
            {
                return false;
            }
        }

        listName = inside.ToString();
        return true;
    }

    /// <summary>
    /// Tells whether a name of the relevance closure stands for an item list.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>True for the name of a list.</returns>
    public static bool IsListName(string name)
    {
        return name.Length > 0 && name[0] == ListNamePrefix;
    }

    /// <summary>
    /// Adds the closure names of the lists that a text reads as whole lists; a transform is never evaluated, so the list it
    /// reads is not added.
    /// </summary>
    /// <param name="text">An Include, Exclude or Remove text, or null.</param>
    /// <param name="into">The list that receives a name per list read.</param>
    public static void AddListNamesOf(string? text, List<string> into)
    {
        if (text is null || !text.Contains(ReferencePrefix, StringComparison.Ordinal))
        {
            return;
        }

        foreach (string name in NamesIn(text))
        {
            into.Add(ListNamePrefix + name);
        }
    }

    /// <summary>
    /// Adds the lists that the references of a statement read; with a reader list, collects the items of named lists that
    /// read a list instead.
    /// </summary>
    private static void Collect(Statement statement, HashSet<string> names, List<ItemStatement>? readers)
    {
        switch (statement)
        {
            case ItemStatement { ItemName: null } item when readers is null:
                AddReadsOfReference(item, names);
                break;
            case ItemStatement { ItemName: not null } item when readers is not null && ReadsAList(item):
                readers.Add(item);
                break;
            case BlockStatement block:
                CollectAll(block.Body, names, readers);
                break;
            case ChooseStatement choose:
                CollectChoose(choose, names, readers);
                break;
        }
    }

    private static void CollectChoose(ChooseStatement choose, HashSet<string> names, List<ItemStatement>? readers)
    {
        for (int index = 0; index < choose.Whens.Count; index++)
        {
            CollectAll(choose.Whens[index].Body, names, readers);
        }

        if (choose.Otherwise is not null)
        {
            CollectAll(choose.Otherwise, names, readers);
        }
    }

    private static void CollectAll(IReadOnlyList<Statement> statements, HashSet<string> names, List<ItemStatement>? readers)
    {
        for (int index = 0; index < statements.Count; index++)
        {
            Collect(statements[index], names, readers);
        }
    }

    /// <summary>
    /// Adds the lists that a read list reads, until a pass adds none. Each further pass adds a name, and the names come from
    /// the statements, so the loop ends.
    /// </summary>
    private static void Close(HashSet<string> names, List<ItemStatement> readers)
    {
        bool added = true;
        while (added)
        {
            int before = names.Count;
            foreach (ItemStatement reader in readers)
            {
                if (names.Contains(reader.ItemName!))
                {
                    AddNamesOf(reader.ValueText, names);
                    AddNamesOf(reader.ExcludeText, names);
                }
            }

            added = names.Count > before;
        }
    }

    private static bool ReadsAList(ItemStatement item)
    {
        return (item.ValueText?.Contains(ReferencePrefix, StringComparison.Ordinal) ?? false)
            || (item.ExcludeText?.Contains(ReferencePrefix, StringComparison.Ordinal) ?? false);
    }

    private static void AddNamesOf(string? text, HashSet<string> names)
    {
        if (text is null || !text.Contains(ReferencePrefix, StringComparison.Ordinal))
        {
            return;
        }

        foreach (string name in NamesIn(text))
        {
            names.Add(name);
        }
    }

    /// <summary>
    /// Lists the names of the lists that a text reads whole, as <c>@(Name)</c> with optional spaces inside the parentheses.
    /// </summary>
    private static IEnumerable<string> NamesIn(string text)
    {
        int start = text.IndexOf(ReferencePrefix, StringComparison.Ordinal);
        while (start >= 0)
        {
            int end = start + ReferencePrefix.Length;
            while (end < text.Length && (IsNameCharacter(text[end]) || text[end] == ' '))
            {
                end++;
            }

            string name = text[(start + ReferencePrefix.Length)..end].Trim();
            if (end < text.Length && text[end] == ')' && IsListOfItems(name))
            {
                yield return name;
            }

            start = text.IndexOf(ReferencePrefix, end, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Tells whether a name read as <c>@(Name)</c> is a named list that the pass evaluates. The ProjectReference items
    /// themselves are the references, not a named list, so a read of them is not decided.
    /// </summary>
    /// <param name="name">The name inside the parentheses, trimmed.</param>
    /// <returns>True for a list that the pass evaluates.</returns>
    public static bool IsListOfItems(string name)
    {
        return name.Length > 0
            && !name.Contains(' ', StringComparison.Ordinal)
            && !string.Equals(name, ProjectReferenceList, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNameCharacter(char character)
    {
        return char.IsLetterOrDigit(character) || character is '_' or '.';
    }
}

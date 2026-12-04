using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Reads the Exclude of an item: literal paths, wildcards, and the entries of item lists read with <c>@(Name)</c>. An Exclude
/// that cannot be decided excludes nothing, so a reference stays.
/// </summary>
internal static class ExcludeReader
{
    /// <summary>
    /// The reason given for a list expression that is not evaluated.
    /// </summary>
    public const string ListExpressionReason = "a transform, a separator or other text around an item list is not evaluated";

    private static readonly string MaxEntriesText = NamedItemLists.MaxEntries.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Gets the full paths and patterns that the Exclude of an item names.
    /// </summary>
    /// <param name="state">The state of the evaluation.</param>
    /// <param name="item">The item.</param>
    /// <param name="file">The file that holds the item.</param>
    /// <param name="lists">The named lists of the evaluation, or null when no ProjectReference reads a list.</param>
    /// <returns>The patterns.</returns>
    public static List<string> Read(ProjectState state, ItemStatement item, SourceFile file, NamedListPass? lists)
    {
        List<string> patterns = [];
        if (item.ExcludeText is null)
        {
            return patterns;
        }

        bool readsLists = item.ExcludeText.Contains(ItemListNames.ReferencePrefix, StringComparison.Ordinal);
        IEnumerable<string> parts = readsLists
            ? ItemListExpression.Split(item.ExcludeText).Select(part => part.Text)
            : item.ExcludeText.Split(';');
        foreach (string part in parts)
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (ItemListNames.TryParseReference(text, out string listName))
            {
                AddExclusionsOf(state, item, file, lists, listName, patterns);
                continue;
            }

            if (text.Contains(ItemListNames.ReferencePrefix, StringComparison.Ordinal))
            {
                Note(state, file, item.Line, "an Exclude with a transform of an item list is not decided; nothing is excluded");
                continue;
            }

            ValueOutcome excluded = state.Expand(text, file, item.Line);
            if (!excluded.IsKnown)
            {
                Note(state, file, item.Line, "the Exclude is not decided: {0}; nothing is excluded", excluded.Reason);
                continue;
            }

            patterns.Add(state.ProjectDirectory.Combine(excluded.Text!.Trim()).Value);
        }

        return patterns;
    }

    private static void AddExclusionsOf(ProjectState state, ItemStatement item, SourceFile file, NamedListPass? lists, string listName, List<string> patterns)
    {
        if (lists is null)
        {
            return;
        }

        List<string> exclusions = lists.ExclusionsOf(listName, out bool tooLarge);
        if (tooLarge)
        {
            state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, item.Line, NamedListPass.ExclusionsCapMessage, MaxEntriesText, listName);
            return;
        }

        patterns.AddRange(exclusions);
    }

    private static void Note(ProjectState state, SourceFile file, int line, string message, string reason = "")
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, line, message, reason);
    }
}

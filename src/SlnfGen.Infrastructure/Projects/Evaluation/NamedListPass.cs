using SlnfGen.Domain.Projects;
using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The named item lists of the item pass: the Include and Remove of each list that a ProjectReference reads, directly or
/// through another list, applied in document order, as MSBuild evaluates static items.
/// </summary>
/// <remarks>
/// An entry whose condition, or a removal of it, cannot be decided stays in the list and is marked uncertain: a ProjectReference
/// that includes the list follows it, and one that excludes the list does not exclude it, so a reference is never dropped on
/// doubt. Entries are full paths resolved against the project folder, wherever the item is declared. A wildcard entry is kept
/// as its pattern with its excludes, and expanded by the run's wildcard cache when it is read.
/// </remarks>
/// <param name="state">The state of the evaluation.</param>
/// <param name="names">The names of the lists that can change an edge.</param>
/// <param name="replay">Walks a kept group or choice of list items, as the item pass walks one.</param>
internal sealed class NamedListPass(ProjectState state, HashSet<string> names, Action<Statement, SourceFile, Verdict> replay)
{
    private static readonly string MaxEntriesText = NamedItemLists.MaxEntries.ToString(CultureInfo.InvariantCulture);
    private static readonly string MaxComparisonsText = NamedItemLists.MaxComparisons.ToString(CultureInfo.InvariantCulture);
    private static readonly string MaxExcludesText = NamedItemLists.MaxExcludesPerEntry.ToString(CultureInfo.InvariantCulture);
    private const string ExcludeCapMessage = "item list {1} would give a wildcard more than {0} excludes, so they are not applied; its items are followed but not excluded";
    private const string StoredExcludesMessage = "the wildcard entries of the item lists would store more than {0} excludes in all, so the rest are not applied; the items of {1} are followed but not excluded";
    /// <summary>
    /// The finding for an Exclude that reads a list whose wildcards expand past the entry cap.
    /// </summary>
    public const string ExclusionsCapMessage = "an Exclude that reads item list {1} would exclude more than {0} paths, so it is not decided; nothing is excluded";

    private static readonly string MaxStoredText = NamedItemLists.MaxStoredExcludes.ToString(CultureInfo.InvariantCulture);
    private static readonly string MaxSegmentsText = GlobPattern.MaxWildcardSegments.ToString(CultureInfo.InvariantCulture);

    private readonly NamedItemLists lists = new();
    private readonly List<DeferredItem> pending = [];
    private readonly Dictionary<string[], string[]> joined = new(ReferenceEqualityComparer.Instance);
    private List<string>? joinedFor;
    private bool replaying;
    private (string Message, string Limit)? excludeLimit;

    /// <summary>
    /// Tells whether a list can change an edge.
    /// </summary>
    /// <param name="listName">The name of the list.</param>
    /// <returns>True when a ProjectReference reads the list, directly or through another list.</returns>
    public bool Reads(string listName)
    {
        return names.Contains(listName);
    }

    /// <summary>
    /// Gets the entries of a list as a ProjectReference Include reads them.
    /// </summary>
    /// <param name="listName">The name of the list.</param>
    /// <returns>The entries; none for a list beyond the entry cap.</returns>
    public IReadOnlyList<ListEntry> EntriesOf(string listName)
    {
        ApplyPending();
        return lists.EntriesOf(listName);
    }

    /// <summary>
    /// Tells whether a list passed the entry cap, so that a reader follows nothing of it.
    /// </summary>
    /// <param name="listName">The name of the list.</param>
    /// <returns>True when the list is not decided.</returns>
    public bool IsTooLarge(string listName)
    {
        ApplyPending();
        return lists.IsTooLarge(listName);
    }

    /// <summary>
    /// Gets the patterns that an Exclude of a list excludes: its certain entries, a wildcard with removals expanded.
    /// </summary>
    /// <param name="listName">The name of the list.</param>
    /// <param name="excludesTooLarge">True when the patterns would pass the entry cap; none are given then, so the Exclude excludes nothing.</param>
    /// <returns>The full paths and patterns.</returns>
    public List<string> ExclusionsOf(string listName, out bool excludesTooLarge)
    {
        ApplyPending();
        excludesTooLarge = false;
        List<string> patterns = [];
        foreach (ListEntry entry in lists.EntriesOf(listName))
        {
            if (!entry.IsCertain)
            {
                continue;
            }

            if (!entry.IsWildcard || entry.Excludes.Length == 0)
            {
                patterns.Add(entry.Path);
                continue;
            }

            WildcardMatches matches = state.ExpandWildcard(entry.Path, entry.Excludes);
            if (matches.TooComplex || matches.Capped || matches.StopReason is not null)
            {
                continue;
            }

            if (matches.Files.Count > NamedItemLists.MaxEntries - patterns.Count)
            {
                excludesTooLarge = true;
                return [];
            }

            patterns.AddRange(matches.Files);
        }

        return patterns;
    }

    /// <summary>
    /// Gets the excludes that a ProjectReference applies to a wildcard entry of a list that it includes: the entry's and its own.
    /// Past the cap of one entry, or the budget of the evaluation, the entry keeps its own excludes only, so it is followed but
    /// not excluded by the reference's Exclude.
    /// </summary>
    /// <param name="entry">The wildcard entry.</param>
    /// <param name="excludes">The patterns of the reference's Exclude.</param>
    /// <param name="limited">Set to true when a limit kept the reference's Exclude out; never set back to false.</param>
    /// <returns>The patterns that the wildcard does not match.</returns>
    public IReadOnlyList<string> ExcludesOf(ListEntry entry, List<string> excludes, ref bool limited)
    {
        if (excludes.Count == 0)
        {
            return entry.Excludes;
        }

        int count = entry.Excludes.Length + excludes.Count;
        if (count > NamedItemLists.MaxExcludesPerEntry || !lists.TryStore(count))
        {
            limited = true;
            return entry.Excludes;
        }

        // The entries of a copied list share their array of excludes, so the joined array is made once for each of them.
        if (!ReferenceEquals(joinedFor, excludes))
        {
            joined.Clear();
            joinedFor = excludes;
        }

        if (!joined.TryGetValue(entry.Excludes, out string[]? both))
        {
            both = [.. entry.Excludes, .. excludes];
            joined[entry.Excludes] = both;
        }

        return both;
    }

    /// <summary>
    /// Reports that a ProjectReference's Exclude was not applied to the wildcard entries of a list that it includes.
    /// </summary>
    /// <param name="file">The file that holds the reference.</param>
    /// <param name="line">The line of the reference.</param>
    /// <param name="listName">The name of the list.</param>
    public void NoteExcludeLimit(SourceFile file, int line, string listName)
    {
        Note(file, line, "the Exclude of a reference to item list {1} would give a wildcard more than {0} excludes, or pass the budget of " + MaxStoredText + " stored excludes, so it is not applied to them; they are followed", MaxExcludesText, listName);
    }

    /// <summary>
    /// Keeps an item of a read list, or a group or choice of such items, until a reference reads a list. The pass then
    /// applies what it kept in document order, so a reader sees the items declared above it; when no reference that reads a
    /// list is applied, their conditions are never read, and a project costs what it cost without lists.
    /// </summary>
    /// <param name="statement">The item, group or choice.</param>
    /// <param name="file">The file that holds it.</param>
    /// <param name="ambient">The verdict of the conditions around it.</param>
    public void Defer(Statement statement, SourceFile file, Verdict ambient)
    {
        if (statement is ItemStatement { ItemName: { } listName } && !names.Contains(listName))
        {
            return;
        }

        if (!replaying)
        {
            pending.Add(new DeferredItem(statement, file, ambient));
            return;
        }

        ApplyStatement(statement, file, ambient);
    }

    private void ApplyPending()
    {
        // A read made while the kept items are applied, such as an Exclude of a list item, sees the lists as they are then.
        if (replaying || pending.Count == 0)
        {
            return;
        }

        replaying = true;
        foreach (DeferredItem deferred in pending)
        {
            ApplyStatement(deferred.Statement, deferred.File, deferred.Ambient);
        }

        pending.Clear();
        replaying = false;
    }

    private void ApplyStatement(Statement statement, SourceFile file, Verdict ambient)
    {
        if (statement is ItemStatement item)
        {
            Apply(item, file, ambient);
            return;
        }

        replay(statement, file, ambient);
    }

    /// <summary>
    /// Applies an item of a list that can change an edge: its Include adds entries, its Remove takes them away.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="file">The file that holds the item.</param>
    /// <param name="ambient">The verdict of the conditions around the item.</param>
    private void Apply(ItemStatement item, SourceFile file, Verdict ambient)
    {
        string listName = item.ItemName!;
        if (!names.Contains(listName) || item.Action is not (ItemAction.Include or ItemAction.Remove) || lists.IsTooLarge(listName))
        {
            return;
        }

        var condition = Verdict.And(ambient, state.ConditionOf(item.ConditionText, file, state.Project.Directory, item.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            Note(file, item.Line, "the condition on item list {1} could not be decided: {0}; its items are followed but not excluded", condition.Reason, listName);
        }

        if (item.Action == ItemAction.Include)
        {
            Include(item, file, listName, certain: !condition.IsUnknown);
        }
        else
        {
            Remove(item, file, listName, certain: !condition.IsUnknown);
        }
    }

    private void Include(ItemStatement item, SourceFile file, string listName, bool certain)
    {
        List<string> excludes = ExcludeReader.Read(state, item, file, this);
        excludeLimit = null;
        List<ListEntry> added = [];
        foreach (ListPart part in ItemListExpression.PartsOf(item))
        {
            if (part.ListName is not null)
            {
                AddEntriesOf(part.ListName, excludes, certain, added, file, item.Line, listName);
            }
            else if (part.IsUndecided)
            {
                Note(file, item.Line, "item list {1} is not decided: {0}; that part of it is not followed or excluded", ExcludeReader.ListExpressionReason, listName);
            }
            else
            {
                AddExpanded(part.Text, excludes, certain, added, file, item.Line, listName);
            }
        }

        if (excludeLimit is { } limit)
        {
            Note(file, item.Line, limit.Message, limit.Limit, listName);
        }

        if (!lists.TryAdd(listName, added))
        {
            Note(file, item.Line, "item list {1} would hold more than {0} entries, so it is not decided; nothing is followed or excluded from it", MaxEntriesText, listName);
        }
    }

    private void AddEntriesOf(string other, List<string> excludes, bool certain, List<ListEntry> added, SourceFile file, int line, string listName)
    {
        if (lists.IsTooLarge(other))
        {
            Note(file, line, "item list {1} reads item list {0}, which is not decided; that part of it is not followed or excluded", other, listName);
            return;
        }

        foreach (ListEntry entry in lists.EntriesOf(other))
        {
            if (entry.IsWildcard)
            {
                added.Add(Excluding(entry, excludes, entry.IsCertain && certain));
            }
            else if (!IsExcluded(entry.Path, excludes, out bool decided))
            {
                added.Add(entry with
                {
                    IsCertain = entry.IsCertain && certain && decided
                });
            }
        }
    }

    private void AddExpanded(string text, List<string> excludes, bool certain, List<ListEntry> added, SourceFile file, int line, string listName)
    {
        ValueOutcome value = state.Expand(text, file, line);
        if (!value.IsKnown)
        {
            Note(file, line, "item list {1} is not decided: {0}; that part of it is not followed or excluded", value.Reason, listName);
            return;
        }

        foreach (string piece in value.Text!.Split(';'))
        {
            string trimmed = piece.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            string path = state.ProjectDirectory.Combine(trimmed).Value;
            if (GlobPattern.IsWildcardSegment(trimmed))
            {
                added.Add(Excluding(new ListEntry(path, trimmed, IsWildcard: true, [], certain), excludes, certain));
            }
            else if (!IsExcluded(path, excludes, out bool decided))
            {
                added.Add(new ListEntry(path, trimmed, IsWildcard: false, [], certain && decided));
            }
        }
    }

    /// <summary>
    /// Gives a wildcard entry the excludes of an Include. A copy past the cap of one entry, or past the budget of the
    /// evaluation, is not made: the entry keeps the excludes it had and is uncertain, so it is followed but not excluded.
    /// </summary>
    private ListEntry Excluding(ListEntry entry, List<string> excludes, bool certain)
    {
        if (excludes.Count == 0)
        {
            return entry with
            {
                IsCertain = certain
            };
        }

        int count = entry.Excludes.Length + excludes.Count;
        if (count > NamedItemLists.MaxExcludesPerEntry || !lists.TryStore(count))
        {
            excludeLimit = count > NamedItemLists.MaxExcludesPerEntry ? (ExcludeCapMessage, MaxExcludesText) : (StoredExcludesMessage, MaxStoredText);
            return entry with
            {
                IsCertain = false
            };
        }

        return entry with
        {
            Excludes = [.. entry.Excludes, .. excludes],
            IsCertain = certain
        };
    }

    private void Remove(ItemStatement item, SourceFile file, string listName, bool certain)
    {
        List<ListEntry> entries = [.. lists.EntriesOf(listName)];
        if (entries.Count == 0)
        {
            return;
        }

        List<Removal>? removals = RemovalsOf(item, file, listName, certain);
        if (removals is null)
        {
            MarkUncertain(entries);
        }
        else
        {
            foreach (Removal removal in removals)
            {
                if (!Apply(removal, entries, file, item.Line, listName))
                {
                    MarkUncertain(entries);
                    break;
                }
            }
        }

        lists.Replace(listName, entries);
    }

    /// <summary>
    /// Gets the patterns that a Remove takes away, or null when the Remove is not decided.
    /// </summary>
    private List<Removal>? RemovalsOf(ItemStatement item, SourceFile file, string listName, bool certain)
    {
        List<Removal> removals = [];
        foreach (ListPart part in ItemListExpression.PartsOf(item))
        {
            if (part.ListName is not null)
            {
                if (!AddListRemovals(part.ListName, certain, removals, file, item.Line, listName))
                {
                    return null;
                }

                continue;
            }

            string reason = part.IsUndecided ? ExcludeReader.ListExpressionReason : string.Empty;
            ValueOutcome value = part.IsUndecided ? ValueOutcome.Unknown(reason) : state.Expand(part.Text, file, item.Line);
            if (!value.IsKnown)
            {
                Note(file, item.Line, "a removal from item list {1} is not decided: {0}; its items are followed but not excluded", value.Reason, listName);
                return null;
            }

            foreach (string piece in value.Text!.Split(';'))
            {
                string trimmed = piece.Trim();
                if (trimmed.Length > 0)
                {
                    removals.Add(new Removal(state.ProjectDirectory.Combine(trimmed).Value, trimmed, GlobPattern.IsWildcardSegment(trimmed), certain));
                }
            }
        }

        return removals;
    }

    /// <summary>
    /// Adds the entries of a list as removals; an entry that is uncertain, or a wildcard with excludes, only may remove.
    /// </summary>
    /// <returns>False when the list is not decided.</returns>
    private bool AddListRemovals(string other, bool certain, List<Removal> removals, SourceFile file, int line, string listName)
    {
        if (lists.IsTooLarge(other))
        {
            Note(file, line, "a removal from item list {1} reads item list {0}, which is not decided; its items are followed but not excluded", other, listName);
            return false;
        }

        foreach (ListEntry entry in lists.EntriesOf(other))
        {
            bool exact = entry.IsCertain && entry.Excludes.Length == 0;
            removals.Add(new Removal(entry.Path, entry.Text, entry.IsWildcard, certain && exact));
        }

        return true;
    }

    /// <summary>
    /// Applies one removal to the entries: a path or pattern drops what it matches, a wildcard entry excludes it.
    /// </summary>
    /// <returns>False when the comparison budget is spent, so the removal is not applied.</returns>
    private bool Apply(Removal removal, List<ListEntry> entries, SourceFile file, int line, string listName)
    {
        List<string>? pattern = removal.IsWildcard ? GlobPattern.Compile(removal.Path) : null;
        if (pattern is not null && GlobPattern.WildcardSegmentCount(pattern) > GlobPattern.MaxWildcardSegments)
        {
            Note(file, line, "the pattern {1} of a removal from an item list has more than {0} segments after the first wildcard, so it is not applied", MaxSegmentsText, removal.Text);
            return true;
        }

        if (!lists.TrySpend(entries.Count))
        {
            Note(file, line, "the removals and excludes of the item lists make more than {0} comparisons, so the rest is not applied; the items of item list {1} are followed but not excluded", MaxComparisonsText, listName);
            return false;
        }

        for (int index = entries.Count - 1; index >= 0; index--)
        {
            ListEntry entry = entries[index];
            if (entry.IsWildcard)
            {
                entries[index] = Excluded(entry, removal, file, line);
            }
            else if (Matches(removal, pattern, entry.Path))
            {
                if (removal.IsCertain)
                {
                    entries.RemoveAt(index);
                }
                else
                {
                    entries[index] = entry with
                    {
                        IsCertain = false
                    };
                }
            }
        }

        return true;
    }

    private ListEntry Excluded(ListEntry entry, Removal removal, SourceFile file, int line)
    {
        if (!removal.IsCertain)
        {
            return entry with
            {
                IsCertain = false
            };
        }

        if (entry.Excludes.Length >= NamedItemLists.MaxExcludesPerEntry)
        {
            Note(file, line, "the wildcard {1} of an item list has more than {0} removals, so the rest are not applied; its items are followed but not excluded", MaxExcludesText, entry.Text);
            return entry with
            {
                IsCertain = false
            };
        }

        if (!lists.TryStore(entry.Excludes.Length + 1))
        {
            Note(file, line, StoredExcludesMessage, MaxStoredText, entry.Text);
            return entry with
            {
                IsCertain = false
            };
        }

        return entry with
        {
            Excludes = [.. entry.Excludes, removal.Path]
        };
    }

    private static bool Matches(Removal removal, List<string>? pattern, string path)
    {
        return pattern is null
            ? string.Equals(removal.Path, path, StringComparison.OrdinalIgnoreCase)
            : GlobPattern.Matches(pattern, GlobPattern.Split(path));
    }

    /// <summary>
    /// Tells whether an Exclude of the item drops a path; an Exclude beyond the comparison budget drops nothing.
    /// </summary>
    private bool IsExcluded(string path, List<string> excludes, out bool decided)
    {
        decided = true;
        if (excludes.Count == 0)
        {
            return false;
        }

        if (!lists.TrySpend(excludes.Count))
        {
            decided = false;
            return false;
        }

        foreach (string exclude in excludes)
        {
            if (GlobPattern.Matches(exclude, path))
            {
                return true;
            }
        }

        return false;
    }

    private static void MarkUncertain(List<ListEntry> entries)
    {
        for (int index = 0; index < entries.Count; index++)
        {
            entries[index] = entries[index] with
            {
                IsCertain = false
            };
        }
    }

    private void Note(SourceFile file, int line, string message, string first, string second)
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, line, message, first, second);
    }

    /// <summary>
    /// One path or pattern that a Remove takes away.
    /// </summary>
    /// <param name="Path">The full path or pattern.</param>
    /// <param name="Text">The text as written, for the findings.</param>
    /// <param name="IsWildcard">True for a pattern.</param>
    /// <param name="IsCertain">False when the removal may not happen.</param>
    private readonly record struct Removal(string Path, string Text, bool IsWildcard, bool IsCertain);
}

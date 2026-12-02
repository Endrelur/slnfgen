using System.Globalization;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The second pass of the evaluation: the ProjectReference items, in document order, after every property of the project is
/// known. An Include adds references, a Remove takes earlier ones away, and an Update changes metadata only, so it leaves the
/// references alone. Metadata never drops a reference.
/// </summary>
/// <remarks>
/// A reference whose condition or value cannot be decided is kept, and it is reported, so the reader never drops a project on
/// doubt. A Remove that cannot be decided does not remove. Paths are relative to the project folder, whichever file holds them,
/// as MSBuild resolves them. A wildcard is expanded against the disk, and only the files that are projects of the solution
/// become references. An item list that an Exclude reads is kept as its evaluated patterns, so the Exclude can name it.
/// </remarks>
internal sealed class ItemPass(ProjectState state)
{
    private const string ListReferencePrefix = "@(";
    private readonly Dictionary<string, List<string>> namedItems = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> excludedListNames = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Evaluates the deferred item statements in the order they were met.
    /// </summary>
    public void Run()
    {
        excludedListNames = ExcludedListNames(state.DeferredItems);
        foreach (DeferredItem deferred in state.DeferredItems)
        {
            Walk(deferred.Statement, deferred.File, deferred.Ambient);
        }
    }

    private void Walk(Statement statement, SourceFile file, Verdict ambient)
    {
        switch (statement)
        {
            case BlockStatement group:
                WalkGroup(group, file, ambient);
                break;
            case ItemStatement { ItemName: not null } list:
                ApplyNamedItem(list, file, ambient);
                break;
            case ItemStatement item:
                ApplyItem(item, file, ambient);
                break;
            case ChooseStatement choose:
                foreach (ChosenBranch branch in ChooseSelector.Select(choose, state, file, state.Project.Directory, ambient))
                {
                    WalkAll(branch.Body, file, branch.Ambient);
                }

                break;
        }
    }

    private void WalkGroup(BlockStatement group, SourceFile file, Verdict ambient)
    {
        var condition = Verdict.And(
            ambient,
            state.ConditionOf(group.ConditionText, file, state.Project.Directory, group.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.UnknownCondition,
                file.FullPath,
                group.Line,
                "the condition on the item group could not be decided: {0}; its items are kept",
                condition.Reason);
        }

        WalkAll(group.Body, file, condition);
    }

    private void WalkAll(IReadOnlyList<Statement> statements, SourceFile file, Verdict ambient)
    {
        for (int index = 0; index < statements.Count; index++)
        {
            Walk(statements[index], file, ambient);
        }
    }

    private void ApplyItem(ItemStatement item, SourceFile file, Verdict ambient)
    {
        var condition = Verdict.And(ambient, state.ConditionOf(item.ConditionText, file, state.Project.Directory, item.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            string effect = item.Action == ItemAction.Remove ? "the removal is not applied" : "the reference is kept";
            state.Diagnostics.Note(
                UnresolvedReferenceKind.UnknownCondition,
                file.FullPath,
                item.Line,
                "the condition on the reference could not be decided: {0}; {1}",
                condition.Reason,
                effect);
        }

        switch (item.Action)
        {
            case ItemAction.Include:
                ApplyInclude(item, file, condition);
                break;
            case ItemAction.Remove:
                ApplyRemove(item, file, condition);
                break;
            case ItemAction.Update:
                CheckUpdate(item, file);
                break;
            default:
                ReportMissingInclude(item, file);
                break;
        }
    }

    /// <summary>
    /// Records the patterns of an item list that an Exclude reads. The list is evaluated only when its name is read, and
    /// only when its condition holds; an item whose condition cannot be decided is not excluded, so the reference is kept.
    /// </summary>
    private void ApplyNamedItem(ItemStatement item, SourceFile file, Verdict ambient)
    {
        string listName = item.ItemName!;
        if (!excludedListNames.Contains(listName))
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
            NoteUnsupported(file, item.Line, $"the condition on item list {listName} could not be decided, so its items are not excluded: {{0}}", condition.Reason);
            return;
        }

        ValueOutcome value = state.Expand(item.ValueText!, file, item.Line);
        if (!value.IsKnown)
        {
            NoteUnsupported(file, item.Line, $"item list {listName} is not decided, so its items are not excluded: {{0}}", value.Reason);
            return;
        }

        if (!namedItems.TryGetValue(listName, out List<string>? patterns))
        {
            patterns = [];
            namedItems.Add(listName, patterns);
        }

        foreach (string part in value.Text!.Split(';'))
        {
            string text = part.Trim();
            if (text.Length > 0)
            {
                patterns.Add(state.ProjectDirectory.Combine(text).Value);
            }
        }
    }

    private void ApplyInclude(ItemStatement item, SourceFile file, Verdict condition)
    {
        ValueOutcome value = state.Expand(item.ValueText!, file, item.Line);
        if (!value.IsKnown)
        {
            ReportUndecidedInclude(item, file, value);
            return;
        }

        if (value.Text!.Trim().Length == 0)
        {
            ReportEmptyInclude(file, item.Line);
            return;
        }

        List<string> excludes = ExcludesOf(item, file);
        foreach (string part in value.Text.Split(';'))
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (IsWildcard(text))
            {
                AddWildcard(text, excludes, file, item.Line);
                continue;
            }

            ProjectPath target = state.ProjectDirectory.Combine(text);
            if (!IsExcluded(target, excludes))
            {
                state.References.Add(target);
            }
        }
    }

    private void ReportUndecidedInclude(ItemStatement item, SourceFile file, ValueOutcome value)
    {
        if (value.IsTooLong && state.IsProjectFile(file))
        {
            state.Diagnostics.Reference(
                UnresolvedReferenceKind.TooLong,
                ReferenceText.Shorten(item.ValueText!),
                value.Reason,
                item.Line);
            return;
        }

        NoteUnsupported(file, item.Line, "the Include is not decided: {0}; the reference is not followed", value.Reason);
    }

    /// <summary>
    /// Gets the patterns that an Exclude names: literal paths, wildcards, and the patterns of item lists read with
    /// <c>@(Name)</c>. An Exclude that cannot be decided excludes nothing, and the reference stays.
    /// </summary>
    private List<string> ExcludesOf(ItemStatement item, SourceFile file)
    {
        List<string> patterns = [];
        if (item.ExcludeText is null)
        {
            return patterns;
        }

        foreach (string part in item.ExcludeText.Split(';'))
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (TryListName(text, out string listName))
            {
                if (namedItems.TryGetValue(listName, out List<string>? listed))
                {
                    patterns.AddRange(listed);
                }

                continue;
            }

            if (text.Contains(ListReferencePrefix, StringComparison.Ordinal))
            {
                NoteUnsupported(file, item.Line, "an Exclude with a transform of an item list is not decided; nothing is excluded");
                continue;
            }

            ValueOutcome excluded = state.Expand(text, file, item.Line);
            if (!excluded.IsKnown)
            {
                NoteUnsupported(file, item.Line, "the Exclude is not decided: {0}; nothing is excluded", excluded.Reason);
                continue;
            }

            patterns.Add(state.ProjectDirectory.Combine(excluded.Text!.Trim()).Value);
        }

        return patterns;
    }

    private void ApplyRemove(ItemStatement item, SourceFile file, Verdict condition)
    {
        if (condition.IsUnknown)
        {
            return;
        }

        ValueOutcome value = state.Expand(item.ValueText!, file, item.Line);
        if (!value.IsKnown)
        {
            NoteUnsupported(file, item.Line, "the Remove is not decided: {0}; no reference is removed", value.Reason);
            return;
        }

        foreach (string part in value.Text!.Split(';'))
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (IsWildcard(text))
            {
                NoteUnsupported(file, item.Line, "wildcards in a Remove are not expanded; no reference is removed");
                continue;
            }

            state.References.Remove(state.ProjectDirectory.Combine(text));
        }
    }

    private void CheckUpdate(ItemStatement item, SourceFile file)
    {
        if (item.ValueText is null)
        {
            return;
        }

        ValueOutcome value = state.Expand(item.ValueText, file, item.Line);
        if (!value.IsKnown)
        {
            NoteUnsupported(file, item.Line, "the Update is not decided: {0}; the metadata is not changed", value.Reason);
        }
    }

    private void ReportMissingInclude(ItemStatement item, SourceFile file)
    {
        if (state.IsProjectFile(file))
        {
            state.Diagnostics.Reference(UnresolvedReferenceKind.MissingInclude, string.Empty, "has no Include attribute", item.Line);
            return;
        }

        NoteUnsupported(file, item.Line, "a ProjectReference has no Include attribute; it is not followed");
    }

    private void ReportEmptyInclude(SourceFile file, int line)
    {
        if (state.IsProjectFile(file))
        {
            state.Diagnostics.Reference(UnresolvedReferenceKind.MissingInclude, string.Empty, "Include is empty", line);
            return;
        }

        NoteUnsupported(file, line, "an Include is empty; it is not followed");
    }

    /// <summary>
    /// Expands a wildcard against the disk. A pattern that matches nothing is information; one that matches more files than
    /// the limit adds none, with a warning.
    /// </summary>
    private void AddWildcard(string text, List<string> excludes, SourceFile file, int line)
    {
        string pattern = state.ProjectDirectory.Combine(text).Value;
        WildcardMatches matches = state.Run.Wildcards.Get(pattern, excludes);
        if (matches.Capped)
        {
            string limit = WildcardExpander.DefaultMaxMatches.ToString(CultureInfo.InvariantCulture);
            state.Diagnostics.Note(
                UnresolvedReferenceKind.WildcardLimit,
                file.FullPath,
                line,
                "the wildcard {1} matches more than {0} files, so none of them is followed",
                limit,
                text);
            return;
        }

        if (matches.Files.Count == 0)
        {
            ReportNoMatch(text, file, line);
            return;
        }

        foreach (string path in matches.Files)
        {
            AddMatch(ProjectPath.From(path));
        }
    }

    private void AddMatch(ProjectPath target)
    {
        // Only a project of the solution is an edge; a matched file outside the solution is not a dependency of the solution.
        ProjectPath relative = state.Run.RelativePaths.Of(state.SolutionDirectory, target);
        if (state.SolutionProjects is null || state.SolutionProjects.Contains(relative))
        {
            state.References.Add(target);
        }
    }

    private void ReportNoMatch(string text, SourceFile file, int line)
    {
        string reason = state.IsProjectFile(file)
            ? "no file matches the wildcard"
            : $"no file matches the wildcard, in {state.Diagnostics.Display(file.FullPath)}";
        state.Diagnostics.Reference(UnresolvedReferenceKind.WildcardNoMatch, text, reason, line);
    }

    private void NoteUnsupported(SourceFile file, int line, string message, string reason = "")
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, line, message, reason);
    }

    private static bool IsExcluded(ProjectPath target, List<string> excludes)
    {
        foreach (string exclude in excludes)
        {
            if (GlobPattern.Matches(exclude, target.Value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryListName(string text, out string listName)
    {
        listName = string.Empty;
        if (!text.StartsWith(ListReferencePrefix, StringComparison.Ordinal) || !text.EndsWith(')'))
        {
            return false;
        }

        string inside = text[ListReferencePrefix.Length..^1].Trim();
        if (inside.Length == 0 || inside.IndexOfAny(['(', ')', ',', '-']) >= 0)
        {
            return false;
        }

        listName = inside;
        return true;
    }

    private static HashSet<string> ExcludedListNames(IReadOnlyList<DeferredItem> items)
    {
        HashSet<string> names = new(StringComparer.OrdinalIgnoreCase);
        foreach (DeferredItem deferred in items)
        {
            CollectListNames(deferred.Statement, names);
        }

        return names;
    }

    private static void CollectListNames(Statement statement, HashSet<string> names)
    {
        switch (statement)
        {
            case ItemStatement { ItemName: null, ExcludeText: not null } item:
                AddListNamesOf(item.ExcludeText, names);
                break;
            case BlockStatement block:
                foreach (Statement child in block.Body)
                {
                    CollectListNames(child, names);
                }

                break;
            case ChooseStatement choose:
                CollectChooseListNames(choose, names);
                break;
        }
    }

    private static void CollectChooseListNames(ChooseStatement choose, HashSet<string> names)
    {
        foreach (Branch when in choose.Whens)
        {
            foreach (Statement child in when.Body)
            {
                CollectListNames(child, names);
            }
        }

        foreach (Statement child in choose.Otherwise ?? [])
        {
            CollectListNames(child, names);
        }
    }

    private static void AddListNamesOf(string excludeText, HashSet<string> names)
    {
        int start = excludeText.IndexOf(ListReferencePrefix, StringComparison.Ordinal);
        while (start >= 0)
        {
            int end = excludeText.IndexOf(')', start);
            if (end < 0)
            {
                return;
            }

            names.Add(excludeText[(start + ListReferencePrefix.Length)..end].Trim());
            start = excludeText.IndexOf(ListReferencePrefix, end, StringComparison.Ordinal);
        }
    }

    private static bool IsWildcard(string text)
    {
        return GlobPattern.IsWildcardSegment(text);
    }
}

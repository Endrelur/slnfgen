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
/// as MSBuild resolves them.
/// </remarks>
internal sealed class ItemPass(ProjectState state)
{
    /// <summary>
    /// Evaluates the deferred item statements in the order they were met.
    /// </summary>
    public void Run()
    {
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

        HashSet<string>? excluded = ExcludedPaths(item, file);
        foreach (string part in value.Text.Split(';'))
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (IsWildcard(text))
            {
                ReportWildcard(text, file, item.Line);
                continue;
            }

            ProjectPath target = state.ProjectDirectory.Combine(text);
            if (excluded is null || !excluded.Contains(target.Value))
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

    private HashSet<string>? ExcludedPaths(ItemStatement item, SourceFile file)
    {
        if (item.ExcludeText is null)
        {
            return null;
        }

        ValueOutcome excluded = state.Expand(item.ExcludeText, file, item.Line);
        if (!excluded.IsKnown)
        {
            NoteUnsupported(file, item.Line, "the Exclude is not decided: {0}; no reference is excluded", excluded.Reason);
            return null;
        }

        HashSet<string> paths = [];
        foreach (string part in excluded.Text!.Split(';'))
        {
            string text = part.Trim();
            if (text.Length == 0)
            {
                continue;
            }

            if (IsWildcard(text))
            {
                NoteUnsupported(file, item.Line, "wildcards in an Exclude are not expanded; the excluded files are not known");
                continue;
            }

            paths.Add(state.ProjectDirectory.Combine(text).Value);
        }

        return paths;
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

    private void ReportWildcard(string text, SourceFile file, int line)
    {
        if (state.IsProjectFile(file))
        {
            state.Diagnostics.Reference(UnresolvedReferenceKind.Wildcard, text, "wildcards are not expanded", line);
            return;
        }

        NoteUnsupported(file, line, "wildcards in an imported file are not expanded in this version; the reference is not followed");
    }

    private void NoteUnsupported(SourceFile file, int line, string message, string reason = "")
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, line, message, reason);
    }

    private static bool IsWildcard(string text)
    {
        return text.IndexOfAny(['*', '?']) >= 0;
    }
}

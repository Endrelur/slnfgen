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
/// become references. A named item list that a reference includes or excludes, directly or through another list, is evaluated
/// with it, in the same document order.
/// </remarks>
internal sealed class ItemPass(ProjectState state)
{
    private NamedListPass? namedLists;

    /// <summary>
    /// Evaluates the deferred item statements in the order they were met.
    /// </summary>
    public void Run()
    {
        HashSet<string> listNames = ItemListNames.Of(state.DeferredItems, state);
        namedLists = listNames.Count == 0 ? null : new NamedListPass(state, listNames, replay: WalkDeferred);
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
                namedLists?.Defer(list, file, ambient);
                break;
            case ItemStatement item:
                ApplyItem(item, file, ambient);
                break;
            case ChooseStatement choose when namedLists is not null && HoldsOnlyLists(choose):
                namedLists.Defer(choose, file, ambient);
                break;
            case ChooseStatement choose:
                WalkChoose(choose, file, ambient);
                break;
        }
    }

    /// <summary>
    /// Walks a group or a choice that the named lists deferred, because it holds items of a read list and no reference.
    /// </summary>
    private void WalkDeferred(Statement statement, SourceFile file, Verdict ambient)
    {
        if (statement is BlockStatement group)
        {
            WalkGroupNow(group, file, ambient);
            return;
        }

        WalkChoose((ChooseStatement)statement, file, ambient);
    }

    private void WalkChoose(ChooseStatement choose, SourceFile file, Verdict ambient)
    {
        foreach (ChosenBranch branch in ChooseSelector.Select(choose, state, file, state.Project.Directory, ambient))
        {
            WalkAll(branch.Body, file, branch.Ambient);
        }
    }

    private void WalkGroup(BlockStatement group, SourceFile file, Verdict ambient)
    {
        // A group that holds no reference and no read item list cannot change an edge, so its condition is not read.
        if (!IsRelevant(group.Body))
        {
            return;
        }

        // A group of list items alone waits until a reference reads the list: its condition is read only then.
        if (namedLists is not null && !HoldsReference(group.Body))
        {
            namedLists.Defer(group, file, ambient);
            return;
        }

        WalkGroupNow(group, file, ambient);
    }

    private void WalkGroupNow(BlockStatement group, SourceFile file, Verdict ambient)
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
            if (state.Run.CollectsEvidence)
            {
                state.Diagnostics.Fact(kind: UnresolvedReferenceKind.UnknownCondition, fullPath: file.FullPath, line: group.Line, names: ConditionNames.Of(group.ConditionText));
            }
        }

        WalkAll(group.Body, file, condition);
    }

    /// <summary>
    /// Tells whether a list of statements holds a ProjectReference or an item list that a reference reads, at any depth.
    /// </summary>
    private bool IsRelevant(IReadOnlyList<Statement> statements)
    {
        return Holds(statements, withLists: true);
    }

    /// <summary>
    /// Tells whether a list of statements holds a ProjectReference at any depth.
    /// </summary>
    private bool HoldsReference(IReadOnlyList<Statement> statements)
    {
        return Holds(statements, withLists: false);
    }

    /// <summary>
    /// Tells whether a choice holds items of a read list and no ProjectReference.
    /// </summary>
    private bool HoldsOnlyLists(ChooseStatement choose)
    {
        return !Holds(choose, withLists: false) && Holds(choose, withLists: true);
    }

    private bool Holds(ChooseStatement choose, bool withLists)
    {
        for (int index = 0; index < choose.Whens.Count; index++)
        {
            if (Holds(choose.Whens[index].Body, withLists))
            {
                return true;
            }
        }

        return choose.Otherwise is not null && Holds(choose.Otherwise, withLists);
    }

    private bool Holds(IReadOnlyList<Statement> statements, bool withLists)
    {
        // An indexed loop, because a foreach over the interface allocates an enumerator per group.
        for (int index = 0; index < statements.Count; index++)
        {
            bool relevant = statements[index] switch
            {
                ItemStatement item => item.ItemName is null || (withLists && (namedLists?.Reads(item.ItemName) ?? false)),
                BlockStatement block => Holds(block.Body, withLists),
                ChooseStatement choose => Holds(choose, withLists),
                _ => false,
            };
            if (relevant)
            {
                return true;
            }
        }

        return false;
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
            if (state.Run.CollectsEvidence)
            {
                state.Diagnostics.Fact(kind: UnresolvedReferenceKind.UnknownCondition, fullPath: file.FullPath, line: item.Line, names: ConditionNames.Of(item.ConditionText));
            }
        }

        switch (item.Action)
        {
            case ItemAction.Include:
                ApplyIncludeWithEdges(item, file, condition);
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
    /// Applies an Include. When its condition is not decided, each edge that the Include keeps is recorded as a fact of that
    /// condition, so that the evidence can name the edge.
    /// </summary>
    private void ApplyIncludeWithEdges(ItemStatement item, SourceFile file, Verdict condition)
    {
        if (!condition.IsUnknown || !state.Run.CollectsEvidence)
        {
            ApplyInclude(item, file, condition);
            return;
        }

        int before = state.References.Targets.Count();
        ApplyInclude(item, file, condition);
        foreach (ProjectPath target in state.References.Targets.Skip(before))
        {
            string relative = state.Run.RelativePaths.Of(state.SolutionDirectory, target).Value;
            state.Diagnostics.Fact(kind: UnresolvedReferenceKind.UnknownCondition, fullPath: file.FullPath, line: item.Line, names: [], target: relative);
        }
    }

    private void ApplyInclude(ItemStatement item, SourceFile file, Verdict condition)
    {
        if (item.ValueText!.Contains(ItemListNames.ReferencePrefix, StringComparison.Ordinal))
        {
            ApplyListInclude(item, file);
            return;
        }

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

        List<string> excludes = ExcludeReader.Read(state, item, file, namedLists);
        ReferenceTargets.AddPaths(state, value.Text, excludes, file, item.Line);
    }

    /// <summary>
    /// Follows an Include that reads item lists: each entry of a list as if written in place, and the other parts as usual.
    /// A list that no item declared adds nothing, as in MSBuild; a transform is not evaluated and is reported.
    /// </summary>
    private void ApplyListInclude(ItemStatement item, SourceFile file)
    {
        List<string> excludes = ExcludeReader.Read(state, item, file, namedLists);
        foreach (ListPart part in ItemListExpression.PartsOf(item))
        {
            if (part.ListName is not null)
            {
                AddEntries(part.ListName, excludes, file, item.Line);
            }
            else if (part.IsUndecided)
            {
                NoteUnsupported(file, item.Line, "the Include is not decided: {0}; the reference is not followed", ExcludeReader.ListExpressionReason);
            }
            else
            {
                ValueOutcome value = state.Expand(part.Text, file, item.Line);
                if (!value.IsKnown)
                {
                    ReportUndecidedInclude(item, file, value);
                    continue;
                }

                ReferenceTargets.AddPaths(state, value.Text!, excludes, file, item.Line);
            }
        }
    }

    private void AddEntries(string listName, List<string> excludes, SourceFile file, int line)
    {
        if (namedLists is null)
        {
            return;
        }

        if (namedLists.IsTooLarge(listName))
        {
            NoteUnsupported(file, line, "the Include reads item list {0}, which is not decided; it is not followed", listName);
            return;
        }

        bool limited = false;
        foreach (ListEntry entry in namedLists.EntriesOf(listName))
        {
            if (entry.IsWildcard)
            {
                ReferenceTargets.AddWildcard(state, entry.Path, entry.Text, namedLists.ExcludesOf(entry, excludes, ref limited), file, line);
                continue;
            }

            ReferenceTargets.AddPath(state, ProjectPath.From(entry.Path), excludes);
        }

        if (limited)
        {
            namedLists.NoteExcludeLimit(file, line, listName);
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

            if (GlobPattern.IsWildcardSegment(text))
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

    private void NoteUnsupported(SourceFile file, int line, string message, string reason = "")
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnsupportedConstruct, file.FullPath, line, message, reason);
    }
}

using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The first pass of the evaluation: properties, imports, and Choose elements, in document order, as MSBuild performs them. The
/// item groups are not evaluated here. They are deferred to the item pass, so that they see the final value of each property.
/// </summary>
/// <remarks>
/// An imported file is followed at the place of its Import element, so the properties it sets are seen by the statements after it.
/// The Directory.Build.props import is decided where Microsoft.Common.props or Sdk.props is imported, before the body, and the
/// Directory.Build.targets import where Microsoft.Common.targets or Sdk.targets is imported, after the body. The framework identifier
/// is derived just before the targets import, so only the targets see it.
/// </remarks>
internal sealed class PropertyPass(ProjectState state)
{
    private readonly PropertyAssignment assignment = new(state);
    private const int MaxDepth = 16;
    /// <summary>
    /// The most imported files that one property pass follows.
    /// </summary>
    internal const int MaxImports = 64;
    private const int MaxImportElements = 1_000;
    private const string DirectoryBuildPropsFile = "Directory.Build.props";
    private const string DirectoryBuildTargetsFile = "Directory.Build.targets";
    private const string DirectoryBuildPropsFileProperty = "_DirectoryBuildPropsFile";
    private const string DirectoryBuildTargetsFileProperty = "_DirectoryBuildTargetsFile";
    private const string PropsSwitch = "ImportDirectoryBuildProps";
    private const string TargetsSwitch = "ImportDirectoryBuildTargets";
    private const string PropsPathProperty = "DirectoryBuildPropsPath";
    private const string TargetsPathProperty = "DirectoryBuildTargetsPath";
    private const string TrueText = "true";
    private static readonly string MaxDepthText = MaxDepth.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static readonly string MaxImportsText = MaxImports.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private static readonly string MaxImportElementsText = MaxImportElements.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// Walks statements in document order under a verdict.
    /// </summary>
    /// <param name="statements">The statements to walk.</param>
    /// <param name="file">The file that holds the statements.</param>
    /// <param name="ambient">The verdict of the conditions that enclose the statements.</param>
    /// <param name="level">The import level of the file: 0 for the project, and one more for each import.</param>
    public void Walk(IReadOnlyList<Statement> statements, SourceFile file, Verdict ambient, int level)
    {
        for (int index = 0; index < statements.Count; index++)
        {
            Statement statement = statements[index];
            switch (statement)
            {
                case PropertyStatement property:
                    assignment.Assign(property, file, ambient);
                    break;
                case BlockStatement { Kind: BlockKind.Items } items:
                    state.DeferredItems.Add(new DeferredItem(items, file, ambient));
                    break;
                case BlockStatement block:
                    WalkBlock(block, file, ambient, level);
                    break;
                case ImportStatement import:
                    FollowImport(import, file, ambient, level);
                    break;
                case ChooseStatement choose:
                    WalkChoose(choose, file, ambient, level);
                    break;
                case ItemStatement item:
                    state.DeferredItems.Add(new DeferredItem(item, file, ambient));
                    break;
            }
        }
    }

    private void WalkBlock(BlockStatement block, SourceFile file, Verdict ambient, int level)
    {
        var condition = Verdict.And(ambient, state.ConditionOf(block.ConditionText, file, file.Directory, block.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            NoteUnknownCondition(file, block.Line, "the condition on the group could not be decided: {1}", string.Empty, condition.Reason);
        }

        Walk(block.Body, file, condition, level);
    }

    private void WalkChoose(ChooseStatement choose, SourceFile file, Verdict ambient, int level)
    {
        foreach (ChosenBranch branch in ChooseSelector.Select(choose, state, file, file.Directory, ambient))
        {
            Walk(branch.Body, file, branch.Ambient, level);
        }
    }

    private void FollowImport(ImportStatement import, SourceFile file, Verdict ambient, int level)
    {
        switch (import.Kind)
        {
            case ImportKind.CommonProps:
                FollowSdk(import, file, ambient, level);
                TriggerDirectoryBuild(DirectoryBuildKind.Props, ambient, level);
                break;
            case ImportKind.CommonTargets:
                FollowSdk(import, file, ambient, level);
                TriggerDirectoryBuild(DirectoryBuildKind.Targets, ambient, level);
                break;
            case ImportKind.External:
                // The project evaluator reports every external import of the project file; no other file reports them.
                break;
            default:
                if (!IsBeyondElementBudget(file, import.Line))
                {
                    FollowFile(import, file, ambient, level);
                }

                break;
        }
    }

    /// <summary>
    /// Follows the Sdk.props or Sdk.targets of an SDK that global.json or the import pins to a version, when the msbuildSdks option
    /// reads it from the package folder; otherwise reports the SDK as not read (GEN009). An SDK without a version, such as
    /// Microsoft.NET.Sdk, keeps its meaning: the place of the Directory.Build import only.
    /// </summary>
    private void FollowSdk(ImportStatement import, SourceFile file, Verdict ambient, int level)
    {
        string? path = state.SdkFileOf(import);
        if (path is null || IsBeyondElementBudget(file, import.Line))
        {
            return;
        }

        var condition = Verdict.And(ambient, state.ConditionOf(import.ConditionText, file, file.Directory, import.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            NoteUnknownCondition(file, import.Line, "the condition of the import could not be decided: {1}", string.Empty, condition.Reason);
        }

        LoadAndWalk(path, condition, level + 1, file.FullPath, import.Line);
    }

    private void FollowFile(ImportStatement import, SourceFile file, Verdict ambient, int level)
    {
        var condition = Verdict.And(ambient, state.ConditionOf(import.ConditionText, file, file.Directory, import.Line));
        if (condition.IsFalse)
        {
            return;
        }

        if (condition.IsUnknown)
        {
            NoteUnknownCondition(file, import.Line, "the condition of the import could not be decided: {1}", string.Empty, condition.Reason);
        }

        StaticImport target = state.OutlineOf(file)?.TargetOf(import) ?? StaticImport.Dynamic;
        if (target.Kind == StaticImportKind.Nothing)
        {
            return;
        }

        if (target.Kind == StaticImportKind.File)
        {
            LoadAndWalk(target.FullPath!, condition, level + 1, file.FullPath, import.Line);
            return;
        }

        ValueOutcome text = state.Expand(import.ProjectText, file, import.Line);
        if (!text.IsKnown)
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.ImportUndecided,
                file.FullPath,
                import.Line,
                "the import path is not decided: {0}; the file is not read",
                text.Reason);
            return;
        }

        string path = text.Text!.Trim();
        if (path.Length == 0)
        {
            return;
        }

        if (path.IndexOfAny(['*', '?']) >= 0)
        {
            FollowWildcard(import, file, path, condition, level);
            return;
        }

        string full = ProjectPath.From(file.Directory).Combine(path).Value;
        LoadAndWalk(full, condition, level + 1, file.FullPath, import.Line);
    }

    /// <summary>
    /// Follows a wildcard import: each file that the pattern matches is read at the place of the import, in import order, as a
    /// literal import would be.
    /// </summary>
    private void FollowWildcard(ImportStatement import, SourceFile file, string pattern, Verdict condition, int level)
    {
        foreach (string match in state.WildcardFilesOf(file, pattern, import.Line))
        {
            LoadAndWalk(match, condition, level + 1, file.FullPath, import.Line);
        }
    }

    private void TriggerDirectoryBuild(DirectoryBuildKind kind, Verdict ambient, int level)
    {
        state.Views?.CheckDirectReads();
        if (kind == DirectoryBuildKind.Props ? state.PropsDone : state.TargetsDone)
        {
            return;
        }

        if (kind == DirectoryBuildKind.Props)
        {
            state.PropsDone = true;
            DefineSdkDefault(DirectoryBuildPropsFileProperty, DirectoryBuildPropsFile);
        }
        else
        {
            state.TargetsDone = true;
            DefineSdkDefault(DirectoryBuildTargetsFileProperty, DirectoryBuildTargetsFile);
            FrameworkDerivation.Derive(state.Properties);
        }

        string switchName = kind == DirectoryBuildKind.Props ? PropsSwitch : TargetsSwitch;
        var enabled = Verdict.And(ambient, SwitchVerdict(switchName));
        if (enabled.IsFalse)
        {
            return;
        }

        if (enabled.IsUnknown)
        {
            NoteUnknownCondition(state.Project, 0, "the switch {0} could not be decided: {1}", switchName, enabled.Reason);
        }

        string? path = DirectoryBuildPath(kind);
        if (path is null || !state.Run.Probes.FileExists(path))
        {
            return;
        }

        LoadAndWalk(path, enabled, level + 1, state.Project.FullPath, 0);
    }

    /// <summary>
    /// Sets the file name that the SDK defines for a Directory.Build file, when the name is still undefined or empty, as
    /// Microsoft.Common.props and Microsoft.Common.targets do before they import the file. A value that a file set before
    /// the import is kept.
    /// </summary>
    private void DefineSdkDefault(string property, string fileName)
    {
        if (!state.Properties.TryGet(property, out ValueOutcome current) || (current.IsKnown && current.Text!.Length == 0))
        {
            state.Properties.Assign(property, ValueOutcome.Known(fileName));
        }
    }

    /// <summary>
    /// Reads the switch that turns a Directory.Build import off. MSBuild imports the file when the switch is undefined, empty or true.
    /// </summary>
    private Verdict SwitchVerdict(string switchName)
    {
        if (!state.Properties.TryGet(switchName, out ValueOutcome value))
        {
            return Verdict.True;
        }

        if (!value.IsKnown)
        {
            return Verdict.Unknown(value.Reason);
        }

        return Verdict.Of(value.Text!.Length == 0 || value.Text.Trim().Equals(TrueText, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Gets the Directory.Build file of a kind that applies to the project: the file the configuration or the project names in
    /// its path property, or else the nearest file above the project. The nearest path is kept in the property, as MSBuild does.
    /// </summary>
    private string? DirectoryBuildPath(DirectoryBuildKind kind)
    {
        string pathProperty = kind == DirectoryBuildKind.Props ? PropsPathProperty : TargetsPathProperty;
        if (state.Properties.TryGet(pathProperty, out ValueOutcome named))
        {
            if (!named.IsKnown)
            {
                return null;
            }

            if (named.Text!.Length > 0)
            {
                return ProjectPath.From(state.Project.Directory).Combine(named.Text).Value;
            }
        }

        string fileName = kind == DirectoryBuildKind.Props ? DirectoryBuildPropsFile : DirectoryBuildTargetsFile;
        string? nearest = state.Run.Probes.FileAbove(fileName, state.Project.Directory);
        state.Properties.Assign(pathProperty, ValueOutcome.Known(nearest ?? string.Empty));
        return nearest;
    }

    /// <summary>
    /// Reads an imported file and walks it, after the checks on the import chain: the depth limit, the cycle check, and the
    /// count limit. Each stop is reported once, and the walk goes on with the rest of the project.
    /// </summary>
    private void LoadAndWalk(string fullPath, Verdict verdict, int level, string importerPath, int line)
    {
        if (IsBeyondLimits(fullPath, level, importerPath, line) || IsMiss(fullPath))
        {
            return;
        }

        state.ImportsFollowed++;
        Result<ProjectDocument> document = state.Run.Document(fullPath);
        if (!document.TryGetValue(out ProjectDocument? parsed))
        {
            document.TryGetError(out Error error);
            state.Diagnostics.NoteUnreadImport(fullPath, line, error.Message);
            return;
        }

        if (parsed.IgnoredImports > 0)
        {
            state.Diagnostics.Note(UnresolvedReferenceKind.ImportLimit, fullPath, 0, "{0}", ImportLimits.TooManyImportsReason);
        }

        state.Run.Outline(fullPath).TryGetValue(out FileOutline? outline);
        IReadOnlyList<Statement> slice = state.Run.Slices.Of(parsed, outline!, state.Scope.Names, state.Run);
        state.ImportChain.Add(fullPath);
        Walk(slice, state.Run.SourceOf(fullPath), verdict, level);
        state.ImportChain.RemoveAt(state.ImportChain.Count - 1);
    }

    private bool IsBeyondLimits(string fullPath, int level, string importerPath, int line)
    {
        if (level > MaxDepth)
        {
            if (!state.DepthReported)
            {
                state.DepthReported = true;
                state.Diagnostics.Note(
                    UnresolvedReferenceKind.ImportLimit,
                    importerPath,
                    line,
                    "the imports are nested deeper than {0} levels, so the rest is not read",
                    MaxDepthText);
            }

            return true;
        }

        if (state.ImportChain.Contains(fullPath))
        {
            state.Diagnostics.Note(
                UnresolvedReferenceKind.ImportCycle,
                fullPath,
                line,
                "closes an import cycle, so the repeat is not read");
            return true;
        }

        if (state.ImportsFollowed >= MaxImports)
        {
            if (!state.CountReported)
            {
                state.CountReported = true;
                state.Diagnostics.Note(
                    UnresolvedReferenceKind.ImportLimit,
                    importerPath,
                    line,
                    "the project imports more than {0} files, so the rest is not read",
                    MaxImportsText);
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Counts the Import elements that one project visits in all its files, and stops at the budget, so that a chain of large
    /// files costs each project a bounded amount whatever its size. The budget is reported once.
    /// </summary>
    private bool IsBeyondElementBudget(SourceFile file, int line)
    {
        state.ImportElementsVisited++;
        if (state.ImportElementsVisited <= MaxImportElements)
        {
            return false;
        }

        if (!state.ElementBudgetReported)
        {
            state.ElementBudgetReported = true;
            state.Diagnostics.Note(
                UnresolvedReferenceKind.ImportLimit,
                file.FullPath,
                line,
                "the project's files have more than {0} Import elements in total, so the rest are not read",
                MaxImportElementsText);
        }

        return true;
    }

    private bool IsMiss(string fullPath)
    {
        if (state.Scope.Contains(fullPath))
        {
            return false;
        }

        // The relevant names do not account for this file: the evaluator starts again with it.
        state.Scope.Misses.Add(fullPath);
        return true;
    }

    private void NoteUnknownCondition(SourceFile file, int line, string message, string subject, string reason)
    {
        state.Diagnostics.Note(UnresolvedReferenceKind.UnknownCondition, file.FullPath, line, message, subject, reason);
    }

    /// <summary>
    /// The two Directory.Build files that MSBuild imports for a project.
    /// </summary>
    private enum DirectoryBuildKind
    {
        Props,
        Targets,
    }
}

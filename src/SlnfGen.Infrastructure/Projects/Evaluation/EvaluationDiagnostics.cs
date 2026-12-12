using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Collects what the evaluation of one project could not decide: the undefined properties, the references in the project file
/// that are skipped, and the constructs and files that the evaluator notes. The findings keep the order of the evaluation. The
/// diagnostics of another operating system, in an evaluation that the systems share, are the first system's until a statement
/// records something else for it; only then do they keep findings of their own.
/// </summary>
/// <param name="solutionDirectory">The folder that the reported paths are relative to.</param>
/// <param name="cache">The findings of the run, so that a finding that many projects share is made once.</param>
/// <param name="leader">The diagnostics of the first operating system, for the diagnostics of another one, or null.</param>
/// <param name="log">The log that keeps the facts of the evidence, or null when the run does not collect evidence. The diagnostics
/// of another operating system share the log of the first system's.</param>
internal sealed class EvaluationDiagnostics(
    ProjectPath solutionDirectory,
    FindingCache cache,
    EvaluationDiagnostics? leader = null,
    SiteLog? log = null)
{
    private readonly List<UnresolvedReference> findings = [];
    private readonly SiteLog? siteLog = leader is null ? log : leader.siteLog;
    private readonly List<string> undefinedNames = [];
    private readonly Dictionary<string, OutsideWildcardImport> outsideImports = leader is null ? new(ImportPaths.Comparer) : leader.outsideImports;
    private readonly HashSet<OutsideWildcardImport> reportedImports = [];
    private List<EvaluationDiagnostics>? followers;

    // The diagnostics of another system hold only what one statement recorded, until they differ from the leader's.
    private bool separate = leader is null;
    private int leaderFindings;
    private int leaderUndefined;

    /// <summary>
    /// Gets or sets a value indicating whether what is recorded stays here, rather than also going to the diagnostics of the
    /// other operating systems: while a statement whose inputs differ by system is evaluated, or once the systems no longer
    /// share the evaluation.
    /// </summary>
    public bool Muted
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the findings, in the order they were made.
    /// </summary>
    public IReadOnlyList<UnresolvedReference> Findings => separate ? findings : leader!.findings;

    /// <summary>
    /// Gets the log of the facts of the evidence, or null when the run does not collect evidence.
    /// </summary>
    public SiteLog? Log => siteLog;

    /// <summary>
    /// Keeps the names of files that a wildcard import matched outside the solution folder out of the findings: a failure to read
    /// one of them is reported for the import, with the count of such files.
    /// </summary>
    /// <param name="import">The import and the count of its matches outside the solution folder.</param>
    /// <param name="paths">The full paths of those matches.</param>
    public void HideNames(OutsideWildcardImport import, IEnumerable<string> paths)
    {
        foreach (string path in paths)
        {
            outsideImports[path] = import;
        }
    }

    /// <summary>
    /// Records an imported file that could not be read; a file that a wildcard matched outside the solution folder is reported for
    /// its import, once, with the count of such files and without its name.
    /// </summary>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="line">The line of the import.</param>
    /// <param name="reason">The failure, which names the file.</param>
    public void NoteUnreadImport(string fullPath, int line, string reason)
    {
        if (!outsideImports.TryGetValue(fullPath, out OutsideWildcardImport? import))
        {
            Note(UnresolvedReferenceKind.ImportUnreadable, fullPath, line, "{0}", reason);
            return;
        }

        if (reportedImports.Add(import))
        {
            Note(
                UnresolvedReferenceKind.ImportUnreadable,
                import.Importer.FullPath,
                import.Line,
                "The import {1} matches {0} files outside the solution folder, and one or more of them could not be read; their names are not shown",
                import.Count.ToString(System.Globalization.CultureInfo.InvariantCulture),
                import.Pattern);
        }
    }

    /// <summary>
    /// Records a property that is used but not defined. It counts as empty, and each name is recorded once per project.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="file">The file where the property is first used.</param>
    /// <param name="line">The line of that use.</param>
    public void Undefined(string name, SourceFile file, int line)
    {
        // Every read is a site of the evidence, not only the first read. The log is shared with the other systems, so the read
        // is logged here once, and not again by the followers.
        OutsideWildcardImport? hidden = HiddenImportOf(file.FullPath);
        siteLog?.Read(hidden?.Importer ?? file, hidden?.Line ?? line, name);
        RecordUndefined(name, file, line);
    }

    /// <summary>
    /// Records a fact about a construct of a file: the names it reads, or the edge it keeps when its condition is not decided.
    /// </summary>
    /// <param name="kind">The kind of the construct, which is the kind of its finding.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="line">The line of the construct.</param>
    /// <param name="names">The property names that the construct reads.</param>
    /// <param name="target">The project that the construct keeps an edge to, relative to the solution folder, or null.</param>
    public void Fact(UnresolvedReferenceKind kind, string fullPath, int line, IReadOnlyList<string> names, string? target = null)
    {
        (fullPath, line) = Shown(fullPath, line);
        siteLog?.Fact(cache.Fact(solutionDirectory: solutionDirectory, construct: kind, fullPath: fullPath, line: line, names: names, function: null, target: target));
    }

    /// <summary>
    /// Starts a statement that another operating system evaluates on its own, before the first system evaluates it.
    /// </summary>
    public void BeginStatement()
    {
        if (!separate)
        {
            findings.Clear();
            undefinedNames.Clear();
            leaderFindings = leader!.findings.Count;
            leaderUndefined = leader.undefinedNames.Count;
        }
    }

    /// <summary>
    /// Ends a statement that another operating system evaluated on its own, after the first system evaluated it. When the two
    /// recorded the same, the diagnostics stay the first system's; otherwise they keep their own from now on.
    /// </summary>
    public void EndStatement()
    {
        if (separate)
        {
            return;
        }

        if (SameTail(findings, leader!.findings, leaderFindings) && SameNames(undefinedNames, leader.undefinedNames, leaderUndefined))
        {
            findings.Clear();
            undefinedNames.Clear();
            return;
        }

        findings.InsertRange(0, leader.findings.Take(leaderFindings));
        undefinedNames.InsertRange(0, leader.undefinedNames.Take(leaderUndefined));
        separate = true;
        leader.followers ??= [];
        leader.followers.Add(this);
    }

    /// <summary>
    /// Records a finding that the run made once, such as GEN009 for an SDK, so that every project that reaches it shares the instance.
    /// </summary>
    /// <param name="finding">The finding.</param>
    public void Record(UnresolvedReference finding)
    {
        Add(finding);
    }

    /// <summary>
    /// Records a reference in the project file that cannot become a project path, with the kind that the user sees.
    /// </summary>
    /// <param name="kind">The kind of the reference.</param>
    /// <param name="text">The reference text.</param>
    /// <param name="reason">Why it is skipped.</param>
    /// <param name="line">The line of the element.</param>
    public void Reference(UnresolvedReferenceKind kind, string text, string reason, int line)
    {
        Add(new UnresolvedReference(Include: text, Reason: reason, Kind: kind, Line: line));
    }

    /// <summary>
    /// Records a construct or a file that the evaluator notes at a location, such as an unknown condition or an unreadable import.
    /// The file is named by its path relative to the solution.
    /// </summary>
    /// <param name="kind">The kind of the note.</param>
    /// <param name="fullPath">The full path of the file where the construct is.</param>
    /// <param name="line">The line of the construct, or 0 when it is not known.</param>
    /// <param name="message">What could not be decided, as a composite format with up to two places.</param>
    /// <param name="first">The text of the first place.</param>
    /// <param name="second">The text of the second place.</param>
    public void Note(
        UnresolvedReferenceKind kind,
        string fullPath,
        int line,
        string message,
        string first = "",
        string second = "")
    {
        (fullPath, line) = Shown(fullPath, line);
        Add(cache.Note(solutionDirectory, kind, fullPath, line, message, first, second));
        if (siteLog is null)
        {
            return;
        }

        if (kind is UnresolvedReferenceKind.UnknownCondition or UnresolvedReferenceKind.UnsupportedConstruct)
        {
            string? function = UnsupportedFunctionName.Of(first) ?? UnsupportedFunctionName.Of(second);
            if (function is not null)
            {
                siteLog.Fact(cache.Fact(solutionDirectory: solutionDirectory, construct: kind, fullPath: fullPath, line: line, names: [], function: function, target: null));
            }
        }
        else if (kind == UnresolvedReferenceKind.WildcardLimit)
        {
            siteLog.Fact(cache.Fact(solutionDirectory: solutionDirectory, construct: kind, fullPath: fullPath, line: line, names: [second], function: null, target: null));
        }
    }

    /// <summary>
    /// Describes a full path relative to the solution folder, as the findings show it.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>The path relative to the solution.</returns>
    public string Display(string fullPath)
    {
        return cache.Display(solutionDirectory, fullPath);
    }

    /// <summary>
    /// Gets the import that matched a file outside the solution folder, or null for any other file. A file that such a file
    /// imports with a wildcard outside the folder leads to the first import of the chain that is not itself hidden.
    /// </summary>
    private OutsideWildcardImport? HiddenImportOf(string fullPath)
    {
        OutsideWildcardImport? hidden = null;
        string path = fullPath;
        for (int step = 0; step <= outsideImports.Count && outsideImports.TryGetValue(path, out OutsideWildcardImport? import); step++)
        {
            hidden = import;
            path = import.Importer.FullPath;
        }

        return hidden;
    }

    /// <summary>
    /// Gets the place that a finding or a fact is shown at: its own, or the import that matched its file outside the solution
    /// folder, whose name is not shown.
    /// </summary>
    private (string FullPath, int Line) Shown(string fullPath, int line)
    {
        OutsideWildcardImport? hidden = HiddenImportOf(fullPath);
        return hidden is null ? (fullPath, line) : (hidden.Importer.FullPath, hidden.Line);
    }

    private static bool SameTail(List<UnresolvedReference> own, List<UnresolvedReference> shared, int start)
    {
        if (own.Count != shared.Count - start)
        {
            return false;
        }

        for (int index = 0; index < own.Count; index++)
        {
            if (!own[index].Equals(shared[start + index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool SameNames(List<string> own, List<string> shared, int start)
    {
        if (own.Count != shared.Count - start)
        {
            return false;
        }

        for (int index = 0; index < own.Count; index++)
        {
            if (!string.Equals(own[index], shared[start + index], StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool Contains(List<string> names, int count, string name)
    {
        for (int index = 0; index < count; index++)
        {
            if (string.Equals(names[index], name, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private void Add(UnresolvedReference finding)
    {
        findings.Add(finding);
        if (followers is not null && !Muted)
        {
            foreach (EvaluationDiagnostics follower in followers)
            {
                follower.Add(finding);
            }
        }
    }

    private void RecordUndefined(string name, SourceFile file, int line)
    {
        if (IsFirstUndefined(name))
        {
            OutsideWildcardImport? hidden = HiddenImportOf(file.FullPath);
            findings.Add(hidden is null
                ? cache.Undefined(solutionDirectory, name, file.FullPath, line)
                : cache.UndefinedOutside(solutionDirectory, name, hidden));
        }

        if (followers is not null && !Muted)
        {
            foreach (EvaluationDiagnostics follower in followers)
            {
                follower.RecordUndefined(name, file, line);
            }
        }
    }

    private bool IsFirstUndefined(string name)
    {
        // A project reads a few dozen undefined names at most, so a list is smaller and as fast as a set. The diagnostics of
        // another system that are still the leader's have seen the names that the leader had seen when the statement began.
        if (!separate && Contains(leader!.undefinedNames, leaderUndefined, name))
        {
            return false;
        }

        if (Contains(undefinedNames, undefinedNames.Count, name))
        {
            return false;
        }

        undefinedNames.Add(name);
        return true;
    }
}

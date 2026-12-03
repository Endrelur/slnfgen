using SlnfGen.Domain.Projects;
using System.Collections.Concurrent;
using System.Globalization;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds one instance of each finding of a run, so that a construct that every project of a chain reaches is described once,
/// not once per project, and the path that a finding shows is made relative to the solution once per file.
/// </summary>
internal sealed class FindingCache
{
    private readonly ConcurrentDictionary<NoteKey, UnresolvedReference> notes = new();
    private readonly ConcurrentDictionary<FactKey, UnresolvedReference> facts = new();
    private readonly ConcurrentDictionary<(string SolutionDirectory, string FullPath), string> displays = new();

    /// <summary>
    /// Gets or sets a value indicating whether the facts that the evidence of a finding names are kept. The run sets it once,
    /// before any evaluation.
    /// </summary>
    public bool CollectsEvidence
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the path of a file as findings show it: relative to the solution folder.
    /// </summary>
    /// <param name="solutionDirectory">The solution folder.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <returns>The relative path.</returns>
    public string Display(ProjectPath solutionDirectory, string fullPath)
    {
        (string, string) key = (solutionDirectory.Value, fullPath);
        if (displays.TryGetValue(key, out string? known))
        {
            return known;
        }

        return displays.GetOrAdd(key, ProjectPath.Relative(solutionDirectory, ProjectPath.From(fullPath)).Value);
    }

    /// <summary>
    /// Gets the finding about a construct of a file.
    /// </summary>
    /// <param name="solutionDirectory">The solution folder.</param>
    /// <param name="kind">The kind of finding.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="line">The line of the construct.</param>
    /// <param name="message">The composite format of the reason, with up to two places.</param>
    /// <param name="first">The text of the first place.</param>
    /// <param name="second">The text of the second place.</param>
    /// <returns>The same finding for the same arguments.</returns>
    public UnresolvedReference Note(
        ProjectPath solutionDirectory,
        UnresolvedReferenceKind kind,
        string fullPath,
        int line,
        string message,
        string first,
        string second)
    {
        var key = new NoteKey(solutionDirectory.Value, kind, fullPath, line, message, first, second);
        if (notes.TryGetValue(key, out UnresolvedReference? known))
        {
            return known;
        }

        var finding = new UnresolvedReference(
            Include: Display(solutionDirectory, fullPath),
            Reason: string.Format(CultureInfo.InvariantCulture, message, first, second),
            Kind: kind,
            Line: line);
        return notes.GetOrAdd(key, finding);
    }

    /// <summary>
    /// Gets the finding about a property that is read before any file defines it.
    /// </summary>
    /// <param name="solutionDirectory">The solution folder.</param>
    /// <param name="name">The property name.</param>
    /// <param name="fullPath">The full path of the file that reads it first.</param>
    /// <param name="line">The line of the read.</param>
    /// <returns>The same finding for the same arguments.</returns>
    public UnresolvedReference Undefined(ProjectPath solutionDirectory, string name, string fullPath, int line)
    {
        var key = new NoteKey(
            solutionDirectory.Value,
            UnresolvedReferenceKind.UndefinedPropertyEmpty,
            fullPath,
            line,
            string.Empty,
            name,
            string.Empty);
        if (notes.TryGetValue(key, out UnresolvedReference? known))
        {
            return known;
        }

        var finding = new UnresolvedReference(
            Include: name,
            Reason: $"first used in '{Display(solutionDirectory, fullPath)}' (line {line})",
            Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
            Line: line);
        return notes.GetOrAdd(key, finding);
    }

    /// <summary>
    /// Gets the fact about a construct of a file: what it reads, the function it calls, or the edge it keeps. A fact is shared by
    /// every project that meets the same construct, so that a site read by many evaluations is one instance.
    /// </summary>
    /// <param name="solutionDirectory">The solution folder.</param>
    /// <param name="construct">The kind of the construct that the fact belongs to.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="line">The line of the construct.</param>
    /// <param name="names">The property names that the construct reads, or the name of the construct.</param>
    /// <param name="function">The function that the construct calls and that is not supported, or null.</param>
    /// <param name="target">The project that the construct keeps an edge to, relative to the solution folder, or null.</param>
    /// <returns>The same fact for the same arguments.</returns>
    public UnresolvedReference Fact(
        ProjectPath solutionDirectory,
        UnresolvedReferenceKind construct,
        string fullPath,
        int line,
        IReadOnlyList<string> names,
        string? function,
        string? target)
    {
        string joined = names.Count == 1 ? names[0] : string.Join('\u001f', names);
        var key = new FactKey(solutionDirectory.Value, construct, fullPath, line, joined, function, target);
        return facts.TryGetValue(key, out UnresolvedReference? known)
            ? known
            : Create(solutionDirectory, key, names);
    }

    /// <summary>
    /// Gets the fact about one property read, which is the most frequent fact. It allocates nothing when the fact is known.
    /// </summary>
    /// <param name="solutionDirectory">The solution folder.</param>
    /// <param name="construct">The kind of the construct that the fact belongs to.</param>
    /// <param name="fullPath">The full path of the file.</param>
    /// <param name="line">The line of the read.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The same fact for the same arguments.</returns>
    public UnresolvedReference Read(ProjectPath solutionDirectory, UnresolvedReferenceKind construct, string fullPath, int line, string name)
    {
        var key = new FactKey(
            SolutionDirectory: solutionDirectory.Value,
            Construct: construct,
            FullPath: fullPath,
            Line: line,
            Names: name,
            Function: null,
            Target: null);
        if (facts.TryGetValue(key, out UnresolvedReference? known))
        {
            return known;
        }

        return Create(solutionDirectory, key, [name]);
    }

    private UnresolvedReference Create(ProjectPath solutionDirectory, FactKey key, IReadOnlyList<string> names)
    {
        var fact = new ReferenceFact(
            Construct: key.Construct,
            File: Display(solutionDirectory, key.FullPath),
            Line: key.Line,
            Names: names,
            Function: key.Function,
            Target: key.Target);
        var created = new UnresolvedReference(Include: key.Names, Reason: string.Empty, Kind: UnresolvedReferenceKind.Fact, Line: key.Line, Fact: fact);
        return facts.GetOrAdd(key, created);
    }

    /// <summary>
    /// What makes two findings the same finding, so that the projects of a run share one instance.
    /// </summary>
    private readonly record struct NoteKey(
        string SolutionDirectory,
        UnresolvedReferenceKind Kind,
        string FullPath,
        int Line,
        string Message,
        string First,
        string Second);

    /// <summary>
    /// What makes two facts the same fact, so that the sites of one construct share one instance.
    /// </summary>
    private readonly record struct FactKey(
        string SolutionDirectory,
        UnresolvedReferenceKind Construct,
        string FullPath,
        int Line,
        string Names,
        string? Function,
        string? Target);
}

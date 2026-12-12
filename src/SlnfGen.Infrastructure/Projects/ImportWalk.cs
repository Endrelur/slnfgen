using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Walks the unconditioned imports of one project's Directory.Build files and records what it finds: a file with
/// ProjectReference items outside a Target, a file that cannot be read, a repeat on its own chain, and a walk that stops at
/// a limit. The walk follows no edge; it only reports.
/// </summary>
/// <remarks>
/// A file that several imports reach is read once and reported once. A repeat on the chain of the file that imports it is a
/// cycle. The depth limit counts the root files as level one, and the count limit counts every distinct file of the walk.
/// </remarks>
internal sealed class ImportWalk(ImportedFileCache files, string solutionDirectory)
{
    /// <summary>
    /// The deepest level of imports that is read. The root files are at level one.
    /// </summary>
    public const int MaxDepth = 16;

    /// <summary>
    /// The most distinct files that one walk reads, counting its root files.
    /// </summary>
    public const int MaxFiles = 64;

    private const string CycleReason = "closes an import cycle, so the repeat is not read";
    private const string DepthReason = "the imports are nested deeper than 16 levels";
    private const string CountReason = "the project imports more than 64 files";

    private readonly List<UnresolvedReference> findings = [];
    private readonly HashSet<string> visited = new(ImportPaths.Comparer);
    private readonly HashSet<string> known = new(ImportPaths.Comparer);
    private readonly Queue<ImportVisit> pending = new();
    private bool depthReported;
    private bool countReported;

    /// <summary>
    /// Walks the imports from the root files and returns what the walk found.
    /// </summary>
    /// <param name="roots">The root files that the project imports, as full paths, in the order MSBuild imports them.</param>
    /// <returns>The findings, in the order the walk met them.</returns>
    public IReadOnlyList<UnresolvedReference> Run(IReadOnlyList<string> roots)
    {
        foreach (string root in roots)
        {
            string? fullPath = ImportPaths.FullPath(root);
            if (fullPath is not null)
            {
                known.Add(fullPath);
                pending.Enqueue(new ImportVisit(fullPath, Depth: 1, Chain: null));
            }
        }

        while (pending.Count > 0)
        {
            ImportVisit visit = pending.Dequeue();
            if (visit.Chain is not null && visit.Chain.Contains(visit.Path, ImportPaths.Comparer))
            {
                findings.Add(Stopped(visit.Path, CycleReason, UnresolvedReferenceKind.ImportCycle));
                continue;
            }

            if (!visited.Add(visit.Path))
            {
                continue;
            }

            if (visit.Depth > MaxDepth)
            {
                ReportDepthOnce(visit.Path);
                continue;
            }

            Read(visit);
        }

        return findings;
    }

    private void ReportDepthOnce(string path)
    {
        if (!depthReported)
        {
            depthReported = true;
            findings.Add(Stopped(path, DepthReason, UnresolvedReferenceKind.ImportLimit));
        }
    }

    private void Read(ImportVisit visit)
    {
        Result<ImportedFile> read = files.Get(visit.Path, solutionDirectory);
        if (!read.TryGetValue(out ImportedFile? file))
        {
            read.TryGetError(out Error error);
            findings.Add(Stopped(visit.Path, error.Message, UnresolvedReferenceKind.ImportUnreadable));
            return;
        }

        if (file.ProjectReferenceCount > 0)
        {
            findings.Add(new UnresolvedReference(
                Include: DisplayOf(visit.Path),
                Reason: $"has {file.ProjectReferenceCount} ProjectReference element(s) outside a Target",
                Kind: UnresolvedReferenceKind.UnfollowedImportReference,
                Line: file.FirstReferenceLine));
        }

        if (file.IgnoredImports > 0)
        {
            findings.Add(Stopped(visit.Path, ImportLimits.TooManyImportsReason, UnresolvedReferenceKind.ImportLimit));
        }

        ImportChain chain = new(visit.Path, visit.Chain);
        foreach (string target in file.Targets)
        {
            if (countReported)
            {
                break;
            }

            // The file that would be the MaxFiles + 1 th distinct file is reported and not queued, so the queue never holds
            // more distinct files than the walk reads. Repeats are still queued, because a repeat can be a cycle.
            if (known.Add(target) && known.Count > MaxFiles)
            {
                countReported = true;
                findings.Add(Stopped(target, CountReason, UnresolvedReferenceKind.ImportLimit));
                break;
            }

            pending.Enqueue(new ImportVisit(target, visit.Depth + 1, chain));
        }
    }

    private UnresolvedReference Stopped(string path, string reason, UnresolvedReferenceKind kind)
    {
        return new UnresolvedReference(Include: DisplayOf(path), Reason: reason, Kind: kind);
    }

    private string DisplayOf(string path)
    {
        return ProjectPath.Relative(ProjectPath.From(solutionDirectory), ProjectPath.From(path)).Value;
    }

    /// <summary>
    /// One file that the walk has to read: its full path, its level, and the chain of files that import it.
    /// </summary>
    /// <param name="Path">The full path of the file.</param>
    /// <param name="Depth">The level of the file. The root files are at level one.</param>
    /// <param name="Chain">The file that imports this one, with its own importers, or null for a root file.</param>
    private sealed record ImportVisit(string Path, int Depth, ImportChain? Chain);

    /// <summary>
    /// One link of an import chain: a file that imports the next file, and the link of the file that imports it.
    /// </summary>
    /// <param name="Path">The full path of the importing file.</param>
    /// <param name="Parent">The link of the file that imports this one, or null for a root file.</param>
    private sealed record ImportChain(string Path, ImportChain? Parent)
    {
        /// <summary>
        /// Tells whether a file is on this chain, that is, whether it imports itself through its own importers.
        /// </summary>
        /// <param name="path">The full path of the file.</param>
        /// <param name="comparer">Compares the full paths of the chain.</param>
        /// <returns>True when the file is this file or one of its importers.</returns>
        public bool Contains(string path, StringComparer comparer)
        {
            for (ImportChain? link = this; link is not null; link = link.Parent)
            {
                if (comparer.Equals(link.Path, path))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

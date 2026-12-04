using SlnfGen.Domain.Projects;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Turns the reads of undefined properties into facts that the projects of a run share, one fact per site, so that a site that
/// every project reads is one instance and the solution can merge the sites of its projects by identity. It is asked once per
/// read when an evaluation joins the union of its project, after the evaluation and not during it; the key is the identity of
/// the parsed file and of the parsed name, so no string is hashed, and a known site is found without a lock.
/// </summary>
internal sealed class SiteFacts
{
    private readonly ConcurrentDictionary<SiteKey, SiteFact> facts = new(new SiteKeyComparer());
    private int count;

    /// <summary>
    /// Gets the fact of the site of a read.
    /// </summary>
    /// <param name="read">The read.</param>
    /// <param name="solutionDirectory">The solution folder, which the file of the fact is relative to.</param>
    /// <param name="findings">The findings of the run, which make the path of the file relative once per file.</param>
    /// <returns>The same fact, with the same number, for every read of the site in the solution.</returns>
    public SiteFact Of(SiteRead read, ProjectPath solutionDirectory, FindingCache findings)
    {
        var key = new SiteKey(read, solutionDirectory.Value);
        if (facts.TryGetValue(key, out SiteFact? known))
        {
            return known;
        }

        // Two threads that meet a new site at once may both take a number; one number is then unused, which costs one bit.
        var fact = new ReferenceFact(
            Construct: UnresolvedReferenceKind.UndefinedPropertyEmpty,
            File: findings.Display(solutionDirectory, read.File.FullPath),
            Line: read.Line,
            Names: [read.Name]);
        return facts.GetOrAdd(key, new SiteFact(Interlocked.Increment(ref count) - 1, fact));
    }

    /// <summary>
    /// A site in one solution.
    /// </summary>
    private readonly record struct SiteKey(SiteRead Read, string SolutionDirectory);

    /// <summary>
    /// Compares sites by the identity of the parsed file and name. Two parsed copies of the same name are two keys with equal
    /// facts, which the solution merges as equal sites.
    /// </summary>
    private sealed class SiteKeyComparer : IEqualityComparer<SiteKey>
    {
        public bool Equals(SiteKey x, SiteKey y)
        {
            return ReferenceEquals(x.Read.File, y.Read.File)
                && x.Read.Line == y.Read.Line
                && ReferenceEquals(x.Read.Name, y.Read.Name)
                && string.Equals(x.SolutionDirectory, y.SolutionDirectory, StringComparison.Ordinal);
        }

        public int GetHashCode(SiteKey obj)
        {
            // The solution folder is left out of the hash: a run has one or a few, and leaving it out keeps the hash free of strings.
            return HashCode.Combine(RuntimeHelpers.GetHashCode(obj.Read.File), obj.Read.Line, RuntimeHelpers.GetHashCode(obj.Read.Name));
        }
    }
}

using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects;

/// <summary>
/// Collects the references of one project while its file is read. A target that appears twice is listed once, at the
/// place where it first appeared, so the output order follows the project file.
/// </summary>
internal sealed class ReferenceCollector
{
    private readonly List<ProjectPath> resolved = [];
    private readonly HashSet<ProjectPath> resolvedSet = [];
    private readonly List<UnresolvedReference> unresolved = [];
    private readonly List<ReferenceFact> facts = [];
    private HashSet<ReferenceFact>? factSet;
    private ulong[] sitesSeen = [];

    /// <summary>
    /// Records a resolved target unless it was already recorded.
    /// </summary>
    /// <param name="target">The referenced project, relative to the solution folder.</param>
    public void AddResolved(ProjectPath target)
    {
        if (resolvedSet.Add(target))
        {
            resolved.Add(target);
        }
    }

    /// <summary>
    /// Records a reference that could not be turned into an edge.
    /// </summary>
    /// <param name="reference">The reference, with its kind and the reason it was skipped. Its text is shortened to the echo limit.</param>
    public void AddUnresolved(UnresolvedReference reference)
    {
        // The text is shortened here, so that a project with many long references keeps only what a message can show.
        string shortened = ReferenceText.Shorten(reference.Include);
        if (ReferenceEquals(shortened, reference.Include))
        {
            unresolved.Add(reference);
            return;
        }

        unresolved.Add(reference with
        {
            Include = shortened,
        });
    }

    /// <summary>
    /// Records a fact about a construct of the project, for the evidence of its finding.
    /// </summary>
    /// <param name="fact">The fact, which the run shares between the evaluations and the projects that meet the construct.</param>
    public void AddFact(ReferenceFact fact)
    {
        // A construct that many evaluations meet is one shared fact, so it is listed once; the set compares instances and
        // hashes no string. Such facts are few: the frequent ones, the reads, are sites.
        factSet ??= new HashSet<ReferenceFact>(ReferenceEqualityComparer.Instance);
        if (factSet.Add(fact))
        {
            facts.Add(fact);
        }
    }

    /// <summary>
    /// Records the fact of a site that reads an undefined property, unless the project already has it. The site is found by
    /// its number in a bit set, so that the many reads of a project cost no hashing.
    /// </summary>
    /// <param name="id">The number of the site in the run, from 0.</param>
    /// <param name="fact">The fact of the site, which the run shares.</param>
    public void AddSite(int id, ReferenceFact fact)
    {
        int word = id >> 6;
        if (word >= sitesSeen.Length)
        {
            Array.Resize(ref sitesSeen, Math.Max(word + 1, sitesSeen.Length * 2));
        }

        ulong bit = 1UL << (id & 63);
        if ((sitesSeen[word] & bit) != 0)
        {
            return;
        }

        sitesSeen[word] |= bit;
        facts.Add(fact);
    }

    /// <summary>
    /// Produces the references of the project from everything recorded so far.
    /// </summary>
    /// <param name="project">The project the references belong to.</param>
    /// <returns>The references of the project.</returns>
    public ProjectReferences Build(ProjectPath project)
    {
        return new ProjectReferences(Project: project, Resolved: resolved, Unresolved: unresolved, Facts: ReferenceFacts.Ordered(facts));
    }
}

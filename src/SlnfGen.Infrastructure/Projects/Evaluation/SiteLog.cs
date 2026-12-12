using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Keeps the facts of one evaluation for the evidence of its findings: the site of each read of an undefined property, and the
/// facts of the constructs that a finding is raised for. Only the thread that evaluates the project appends to it, so it takes
/// no lock. A read finds its site in the run's table without a lock and without composing a string, and the log keeps the
/// shared site, so that the union of the project only sets a bit per site.
/// </summary>
/// <param name="sites">The sites of the run, which number each site once.</param>
/// <param name="solutionDirectory">The solution folder, which the files of the facts are relative to.</param>
/// <param name="findings">The run's cache, which shares the display path of each file.</param>
internal sealed class SiteLog(SiteFacts sites, ProjectPath solutionDirectory, FindingCache findings)
{
    private readonly List<SiteFact> reads = [];
    private readonly List<ReferenceFact> facts = [];

    /// <summary>
    /// Gets the facts of the constructs that a finding was raised for.
    /// </summary>
    public IReadOnlyList<ReferenceFact> Facts => facts;

    /// <summary>
    /// Records a read of an undefined property.
    /// </summary>
    /// <param name="file">The file of the read.</param>
    /// <param name="line">The line of the read.</param>
    /// <param name="name">The property name, as the parsed text holds it.</param>
    public void Read(SourceFile file, int line, string name)
    {
        reads.Add(sites.Of(read: new SiteRead(file, line, name), solutionDirectory: solutionDirectory, findings: findings));
    }

    /// <summary>
    /// Records the fact of a construct that a finding was raised for.
    /// </summary>
    /// <param name="fact">The fact, which the run shares between the projects that meet the construct.</param>
    public void Fact(ReferenceFact fact)
    {
        facts.Add(fact);
    }

    /// <summary>
    /// Adds the facts of the log to the references of its project, each site once.
    /// </summary>
    /// <param name="collector">The references of the project.</param>
    /// <param name="isOuter">True for the outer evaluation of a multi-target project, whose reads of TargetFramework are left out
    /// as its finding is.</param>
    public void AddTo(ReferenceCollector collector, bool isOuter)
    {
        foreach (SiteFact site in reads)
        {
            if (!isOuter || !FrameworkDimension.IsFrameworkProperty(site.Fact.Names[0]))
            {
                collector.AddSite(id: site.Id, fact: site.Fact);
            }
        }

        foreach (ReferenceFact fact in facts)
        {
            collector.AddFact(fact);
        }
    }
}

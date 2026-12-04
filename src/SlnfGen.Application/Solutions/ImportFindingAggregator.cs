using SlnfGen.Application.Findings;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Collects the evaluation references of one solution and writes them as summary findings: one GEN006 per file that has
/// undecidable constructs, and one GEN007 for all undefined properties. A single item keeps its own message. It also keeps the
/// facts of each construct, so that the evidence of each finding names the sites, the projects and the edges. A run that does not
/// collect evidence keeps none of that: its findings are the same, and their evidence is empty.
/// </summary>
/// <param name="collectEvidence">True to keep the projects, sites and facts that the evidence names, for a JSON report.</param>
internal sealed class ImportFindingAggregator(bool collectEvidence)
{
    private const int NamesInMessage = 10;

    private readonly Dictionary<string, UnresolvedReference> undefinedProperties = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PropertySites> sitesByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<UnresolvedReference>> undecidedByFile = new(StringComparer.Ordinal);
    private readonly List<string> undecidedFiles = [];
    private readonly Dictionary<UnresolvedReference, ProjectList?> projectsByItem = [];
    private readonly Dictionary<ConstructKey, ConstructFacts> factsByConstruct = [];
    private readonly Dictionary<ReferenceFact, ConstructFacts> factsByInstance = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<ReferenceFact> seenReads = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Adds one reference of a project. The first use of a property is kept, and each distinct construct of a file is counted once,
    /// with every project that reaches it.
    /// </summary>
    /// <param name="reference">The reference, as the reader reports it.</param>
    /// <param name="source">The project whose evaluation reported it.</param>
    public void Add(UnresolvedReference reference, ProjectPath source)
    {
        if (reference.Kind == UnresolvedReferenceKind.UndefinedPropertyEmpty)
        {
            undefinedProperties.TryAdd(reference.Include, reference);
            if (collectEvidence)
            {
                SitesOf(reference.Include).Projects.Add(source.Value);
            }

            return;
        }

        if (projectsByItem.TryGetValue(reference, out ProjectList? projects))
        {
            projects?.Add(source.Value);
            return;
        }

        ProjectList? created = collectEvidence ? new ProjectList() : null;
        created?.Add(source.Value);
        projectsByItem.Add(reference, created);
        if (!undecidedByFile.TryGetValue(reference.Include, out List<UnresolvedReference>? items))
        {
            items = [];
            undecidedByFile.Add(reference.Include, items);
            undecidedFiles.Add(reference.Include);
        }

        items.Add(reference);
    }

    /// <summary>
    /// Adds one fact of a project: a site that reads an undefined property, or a construct's function or edge.
    /// </summary>
    /// <param name="source">The project whose evaluation reported the fact.</param>
    /// <param name="fact">The fact.</param>
    public void AddFact(ProjectPath source, ReferenceFact fact)
    {
        if (!collectEvidence)
        {
            return;
        }

        if (fact.Construct == UnresolvedReferenceKind.UndefinedPropertyEmpty)
        {
            // The reader shares the fact of a site between the projects that read it, so a site that every project reads is
            // merged once, by identity. The projects of a property come from its findings, which every reading project has.
            if (!seenReads.Add(fact))
            {
                return;
            }

            foreach (string name in fact.Names)
            {
                SitesOf(name).Add(new EvidenceSite(fact.File, fact.Line));
            }

            return;
        }

        // The reader shares a construct's fact between the projects that meet it, so a fact seen before is found by identity,
        // without hashing its file, and only its edge, which names the project, is new.
        if (factsByInstance.TryGetValue(fact, out ConstructFacts? known))
        {
            known.AddEdge(fact, source.Value);
            return;
        }

        var key = new ConstructKey(fact.Construct, fact.File, fact.Line);
        if (!factsByConstruct.TryGetValue(key, out ConstructFacts? facts))
        {
            facts = new ConstructFacts();
            factsByConstruct.Add(key, facts);
        }

        factsByInstance.Add(fact, facts);
        facts.Absorb(fact, source.Value);
    }

    /// <summary>
    /// Appends the summary findings: GEN006 per file in the order the files were first seen, then one GEN007.
    /// </summary>
    /// <param name="findings">The list that receives the findings.</param>
    public void AddFindings(List<Finding> findings)
    {
        foreach (string file in undecidedFiles)
        {
            findings.Add(UndecidedFileFinding(undecidedByFile[file]));
        }

        if (undefinedProperties.Count > 0)
        {
            findings.Add(UndefinedPropertiesFinding());
        }
    }

    private Finding UndecidedFileFinding(List<UnresolvedReference> items)
    {
        List<UnresolvedReference> sorted = [.. items.OrderBy(item => item.Line).ThenBy(item => item.Reason, StringComparer.Ordinal)];
        (IReadOnlyList<FindingEvidence> Elements, int Omitted) evidence = collectEvidence
            ? EvidenceBuilder.Finish(sorted.Select(ElementOf))
            : ([], 0);
        if (items.Count == 1)
        {
            Finding single = SolutionFindings.ImportWarning(items[0]);
            return single with
            {
                Evidence = evidence.Elements,
                EvidenceOmitted = evidence.Omitted,
            };
        }

        UnresolvedReference first = sorted[0];
        string firstLine = first.Line > 0 ? $"the first at line {first.Line}: " : "the first: ";
        Finding template = SolutionFindings.ImportWarning(first);
        return template with
        {
            Message = $"In '{ReferenceText.Shorten(first.Include)}': {items.Count} constructs could not be decided, "
                + $"{firstLine}{TrimPeriod(first.Reason)}.",
            Details = [.. sorted.Select(item => item.Line > 0
                ? $"line {item.Line}: {TrimPeriod(item.Reason)}"
                : TrimPeriod(item.Reason))],
            Evidence = evidence.Elements,
            EvidenceOmitted = evidence.Omitted,
        };
    }

    private Finding UndefinedPropertiesFinding()
    {
        List<string> names = [.. undefinedProperties.Keys.OrderBy(name => name, StringComparer.Ordinal)];
        (IReadOnlyList<FindingEvidence> Elements, int Omitted) evidence = collectEvidence
            ? EvidenceBuilder.Finish(names.Select(PropertyElement))
            : ([], 0);
        if (names.Count == 1)
        {
            Finding single = SolutionFindings.ImportWarning(undefinedProperties[names[0]]);
            return single with
            {
                Evidence = evidence.Elements,
                EvidenceOmitted = evidence.Omitted,
            };
        }

        string shown = string.Join(", ", names.Take(NamesInMessage));
        string more = names.Count > NamesInMessage ? $", and {names.Count - NamesInMessage} more" : string.Empty;
        Finding template = SolutionFindings.ImportWarning(undefinedProperties[names[0]]);
        return template with
        {
            Message = $"{names.Count} properties are not defined, so they count as empty: {shown}{more}.",
            Details = [.. names.Select(name => $"{name}: {undefinedProperties[name].Reason}")],
            Evidence = evidence.Elements,
            EvidenceOmitted = evidence.Omitted,
        };
    }

    private FindingEvidence ElementOf(UnresolvedReference item)
    {
        var key = new ConstructKey(item.Kind, item.Include, item.Line);
        ConstructFacts? facts = factsByConstruct.GetValueOrDefault(key);
        return EvidenceBuilder.Build(
            kind: KindOf(item.Kind, facts?.Function is not null),
            file: item.Include,
            line: item.Line,
            properties: facts?.Names ?? Enumerable.Empty<string>(),
            function: facts?.Function,
            dimension: null,
            sites: [],
            projects: projectsByItem[item]?.Items ?? Enumerable.Empty<string>(),
            edges: facts?.Edges ?? Enumerable.Empty<EvidenceEdge>());
    }

    private FindingEvidence PropertyElement(string name)
    {
        PropertySites sites = sitesByName[name];
        EvidenceSite first = sites.Sites.FirstOrDefault() ?? new EvidenceSite(string.Empty, 0);
        return EvidenceBuilder.Build(
            kind: EvidenceKind.UndefinedProperty,
            file: first.File,
            line: first.Line,
            properties: [name],
            function: null,
            dimension: null,
            sites: sites.Sites,
            projects: sites.Projects.Items,
            edges: [],
            siteCount: sites.SiteCount);
    }

    private static EvidenceKind KindOf(UnresolvedReferenceKind kind, bool isFunction)
    {
        if (isFunction)
        {
            return EvidenceKind.UnsupportedFunction;
        }

        return kind switch
        {
            UnresolvedReferenceKind.UnknownCondition => EvidenceKind.UndecidedCondition,
            UnresolvedReferenceKind.ImportUnreadable or UnresolvedReferenceKind.ImportCycle => EvidenceKind.UnreadImport,
            UnresolvedReferenceKind.ImportLimit => EvidenceKind.ImportLimit,
            UnresolvedReferenceKind.WildcardLimit => EvidenceKind.WildcardLimit,
            UnresolvedReferenceKind.DimensionLimit => EvidenceKind.DimensionLimit,
            _ => EvidenceKind.UnsupportedConstruct,
        };
    }

    private PropertySites SitesOf(string name)
    {
        if (!sitesByName.TryGetValue(name, out PropertySites? sites))
        {
            sites = new PropertySites();
            sitesByName.Add(name, sites);
        }

        return sites;
    }

    private static string TrimPeriod(string text)
    {
        return text.TrimEnd('.');
    }

    private static readonly Comparer<EvidenceSite> SiteComparer = Comparer<EvidenceSite>.Create((left, right) =>
    {
        int file = string.CompareOrdinal(left.File, right.File);
        return file != 0 ? file : left.Line.CompareTo(right.Line);
    });

    /// <summary>
    /// The sites that read one property, kept in order and cut at the site cap, and the projects whose evaluation reached a site.
    /// A solution can have many sites of one property, so only the first ones in order are kept, with a flag for the rest.
    /// </summary>
    private sealed class PropertySites
    {
        private readonly HashSet<EvidenceSite> seen = [];
        private readonly SortedSet<EvidenceSite> kept = new(SiteComparer);

        /// <summary>
        /// Gets the first sites in file and line order, at most the site cap. The rest are counted, not kept.
        /// </summary>
        public IReadOnlyCollection<EvidenceSite> Sites => kept;

        /// <summary>
        /// Gets the number of distinct sites, exact however many there are.
        /// </summary>
        public int SiteCount => seen.Count;

        public ProjectList Projects { get; } = new();

        public void Add(EvidenceSite site)
        {
            if (!seen.Add(site))
            {
                return;
            }

            if (kept.Count < EvidenceBuilder.MaxSites)
            {
                kept.Add(site);
            }
            else if (SiteComparer.Compare(site, kept.Max) < 0)
            {
                kept.Remove(kept.Max!);
                kept.Add(site);
            }
        }
    }

    /// <summary>
    /// The function and the edges that a construct keeps, and the names it reads, gathered from its facts.
    /// </summary>
    private sealed class ConstructFacts
    {
        public SortedSet<string> Names { get; } = new(StringComparer.Ordinal);

        private string? function;

        public string? Function => function;

        public HashSet<EvidenceEdge> Edges { get; } = [];

        public void Absorb(ReferenceFact fact, string project)
        {
            foreach (string name in fact.Names)
            {
                Names.Add(name);
            }

            function ??= fact.Function;
            AddEdge(fact, project);
        }

        public void AddEdge(ReferenceFact fact, string project)
        {
            if (fact.Target is not null)
            {
                Edges.Add(new EvidenceEdge(From: project, To: fact.Target));
            }
        }
    }

    /// <summary>
    /// The projects that reach a construct, in the order of the solution. The solution adds the references of one project after
    /// another, so a project that adds a construct twice adds it in a row, and comparing with the last one keeps the list free
    /// of repeats without a set. The evidence sorts and cuts it.
    /// </summary>
    private sealed class ProjectList
    {
        private readonly List<string> items = [];

        public IReadOnlyList<string> Items => items;

        public void Add(string project)
        {
            if (items.Count == 0 || !string.Equals(items[^1], project, StringComparison.Ordinal))
            {
                items.Add(project);
            }
        }
    }

    /// <summary>
    /// What identifies a construct across the projects that reach it: its kind, its file and its line.
    /// </summary>
    private readonly record struct ConstructKey(UnresolvedReferenceKind Kind, string File, int Line);
}

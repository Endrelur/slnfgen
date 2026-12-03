using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates a project once per combination of its enumerated dimensions and unions the references. The order is the operating system,
/// then the configuration, then the platform; each outer evaluation is followed by one inner evaluation per target framework entry.
/// The count is exact: an outer evaluation costs 1, plus the entries of its framework list, and the limit is checked before each one.
/// An edge that some but not every operating system adds is reported once, as GEN010 (information). The evaluations of the first
/// operating system are shared with the others while their inputs differ only where the outcome is the same; then the other
/// systems take those evaluations, with their own findings, and run no pass of their own.
/// </summary>
internal sealed class EvaluationWalk(
    EvaluationRun run,
    EvaluationPasses passes,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configured,
    DimensionUse use,
    SourceFile source,
    ProjectScope scope,
    IReadOnlyList<string> systems)
{
    // A hostile or generated list could ask for any number of evaluations; the largest need measured on the corpus is 27.
    /// <summary>
    /// The most evaluations that one project makes for its dimensions (operating system, configuration, platform, the outer
    /// evaluation and the target frameworks). The largest need measured on the corpus is 27.
    /// </summary>
    private const int MaxEvaluations = 64;
    private static readonly string MaxEvaluationsText = MaxEvaluations.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private const string LimitMessage =
        "the project needs more evaluations for its dimensions ({0}) than the limit of {1}; the first {1} are evaluated and the rest are not";

    private readonly string firstSystem = systems[0];
    private readonly string firstConfiguration = ValueOf(configured, DimensionValues.ConfigurationProperty, DimensionValues.FirstConfiguration);
    private readonly string firstPlatform = ValueOf(configured, DimensionValues.PlatformProperty, DimensionValues.FirstPlatform);
    private readonly Func<ProjectScope, bool> keepsMarks = pass => DimensionUse.KeepsMarks(pass, configured);
    private readonly IReadOnlyList<string> otherSystems = OtherSystems(run, use, systems);
    private readonly List<ProjectState> sharedEvaluations = [];

    // The systems that took the first system's evaluations, with how many each took, for the edges of a walk that the limit cuts.
    private readonly List<(string System, int Evaluations)> sharedWalks = [];
    private ProjectScope current = scope;
    private bool sharing;
    private int replayed;

    // The first evaluation of the project is counted before the walk starts, whether or not the walk reuses it.
    private int evaluations = 1;

    public ProjectReferences Run(ProjectState first, ProjectPath project)
    {
        sharing = otherSystems.Count > 0 && first.Views is { Diverged: false };
        ReferenceUnion union = new(run, solutionDirectory);
        Dictionary<string, HashSet<string>>? edges = use.OperatingSystem ? [] : null;
        if (!WalkSystems(union, first, edges))
        {
            union.Add(LimitFinding());
        }

        if (edges is not null)
        {
            AddOperatingSystemEdges(union, edges, systems);
        }

        return union.Build(project);
    }

    /// <summary>
    /// Gets the operating systems after the first, which share the evaluations of the first when the run shares systems.
    /// </summary>
    public static IReadOnlyList<string> OtherSystems(EvaluationRun run, DimensionUse use, IReadOnlyList<string> systems)
    {
        return use.OperatingSystem && run.SharesSystems ? [.. systems.Skip(1)] : [];
    }

    private static string ValueOf(IReadOnlyDictionary<string, string> configuredValues, string name, string fallback)
    {
        return configuredValues.TryGetValue(name, out string? value) ? value : fallback;
    }

    private bool WalkSystems(ReferenceUnion union, ProjectState first, Dictionary<string, HashSet<string>>? edges)
    {
        IReadOnlyList<string> walked = use.OperatingSystem ? systems : [firstSystem];
        foreach (string system in walked)
        {
            replayed = 0;
            bool complete = WalkSystem(union, first, system, EdgesFor(edges, system));
            if (edges is not null && sharing)
            {
                sharedWalks.Add((system, string.Equals(system, firstSystem, StringComparison.Ordinal) ? sharedEvaluations.Count : replayed));
            }

            if (!complete)
            {
                AddSharedEdges(edges);
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Gives the set that collects a system's edges, or null when they are not compared. The edges of each system are compared
    /// only when another system is evaluated on its own: an evaluation that the systems share gives every system the same
    /// edges. The first system's edges are those of its evaluations.
    /// </summary>
    private HashSet<string>? EdgesFor(Dictionary<string, HashSet<string>>? edges, string system)
    {
        if (edges is null || sharing || string.Equals(system, firstSystem, StringComparison.Ordinal))
        {
            return null;
        }

        if (edges.Count == 0)
        {
            edges[firstSystem] = EdgesOf(sharedEvaluations);
        }

        HashSet<string> systemEdges = new(StringComparer.Ordinal);
        edges[system] = systemEdges;
        return systemEdges;
    }

    private bool WalkSystem(ReferenceUnion union, ProjectState first, string system, HashSet<string>? systemEdges)
    {
        IReadOnlyList<string> configurations = use.Configuration
            ? DimensionValues.ValuesOf(first.Properties, DimensionValues.ConfigurationsProperty, DimensionValues.DefaultConfigurations, firstConfiguration)
            : [firstConfiguration];
        IReadOnlyList<string> platforms = use.Platform
            ? DimensionValues.ValuesOf(first.Properties, DimensionValues.PlatformsProperty, DimensionValues.DefaultPlatforms, firstPlatform)
            : [firstPlatform];
        foreach (string configuration in configurations)
        {
            foreach (string platform in platforms)
            {
                if (!AddCombination(union, first, system, configuration, platform, systemEdges))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private bool AddCombination(
        ReferenceUnion union,
        ProjectState first,
        string system,
        string configuration,
        string platform,
        HashSet<string>? systemEdges)
    {
        ProjectState outer = first;
        IReadOnlyList<UnresolvedReference>? findings = null;
        if (IsFirst(system, configuration, platform))
        {
            sharedEvaluations.Add(first);
        }
        else
        {
            if (!Reserve())
            {
                return false;
            }

            if (IsShared(system))
            {
                (outer, findings) = Replay(system);
            }
            else
            {
                CountOuter(system, configuration, platform);
                outer = Evaluate(system, DimensionValues.Combination(configured, system, configuration, platform, framework: null), keepsMarks);
            }
        }

        RecordEdges(systemEdges, outer);
        bool crossTargeting = FrameworkDimension.IsCrossTargeting(outer.Properties);
        AddTo(union, outer, findings, crossTargeting);
        return !(use.Framework && crossTargeting) || AddFrameworks(union, outer, system, configuration, platform, systemEdges);
    }

    private bool AddFrameworks(
        ReferenceUnion union,
        ProjectState outer,
        string system,
        string configuration,
        string platform,
        HashSet<string>? systemEdges)
    {
        foreach (string framework in FrameworkDimension.EntriesOf(outer.Properties))
        {
            if (!Reserve())
            {
                return false;
            }

            ProjectState inner;
            IReadOnlyList<UnresolvedReference>? findings = null;
            if (IsShared(system))
            {
                (inner, findings) = Replay(system);
            }
            else
            {
                run.Dimensions.Count(EvaluationDimension.TargetFramework);
                inner = Evaluate(system, DimensionValues.Combination(configured, system, configuration, platform, framework), static _ => false);
            }

            RecordEdges(systemEdges, inner);
            AddTo(union, inner, findings, isOuter: false);
        }

        return true;
    }

    /// <summary>
    /// Tells whether an evaluation of a system is taken from the first system's: the system is not the first, and every
    /// evaluation of the first system was shared.
    /// </summary>
    private bool IsShared(string system)
    {
        return sharing && !string.Equals(system, firstSystem, StringComparison.Ordinal);
    }

    /// <summary>
    /// Evaluates a combination. An evaluation of the first system is shared with the others while they share; once one is not,
    /// the others are evaluated on their own, and the first system's later evaluations no longer share.
    /// </summary>
    private ProjectState Evaluate(string system, IReadOnlyDictionary<string, string> properties, Func<ProjectScope, bool> marks)
    {
        bool first = string.Equals(system, firstSystem, StringComparison.Ordinal);
        ProjectState state = passes.Evaluate(current.Again(), properties, marks, first && sharing ? otherSystems : [], out current);
        if (first)
        {
            sharing &= state.Views is { Diverged: false };
            sharedEvaluations.Add(state);
        }

        return state;
    }

    /// <summary>
    /// Takes the next evaluation of the first system for another system, with the findings of that system.
    /// </summary>
    private (ProjectState State, IReadOnlyList<UnresolvedReference> Findings) Replay(string system)
    {
        run.Dimensions.Count(EvaluationDimension.SharedOperatingSystem);
        ProjectState state = sharedEvaluations[replayed];
        replayed++;
        return (state, state.Views!.FindingsOf(system));
    }

    /// <summary>
    /// Adds an evaluation to the union. An evaluation that another system takes with the first system's findings adds nothing
    /// that the first system's did not, so it is skipped.
    /// </summary>
    private static void AddTo(ReferenceUnion union, ProjectState state, IReadOnlyList<UnresolvedReference>? findings, bool isOuter)
    {
        if (findings is null)
        {
            union.Add(state, state.Diagnostics.Findings, isOuter);
        }
        else if (!ReferenceEquals(findings, state.Diagnostics.Findings))
        {
            union.Add(state, findings, isOuter);
        }
    }

    private HashSet<string> EdgesOf(List<ProjectState> states, int count = int.MaxValue)
    {
        HashSet<string> set = new(StringComparer.Ordinal);
        for (int index = 0; index < states.Count && index < count; index++)
        {
            RecordEdges(set, states[index]);
        }

        return set;
    }

    /// <summary>
    /// Gives each system that took the first system's evaluations the edges of those it took, when the limit cuts the walk: a
    /// system that the limit cut short can then miss an edge that the others add. A walk that the limit does not cut gives every
    /// such system the same edges, so none are compared.
    /// </summary>
    private void AddSharedEdges(Dictionary<string, HashSet<string>>? edges)
    {
        if (edges is null)
        {
            return;
        }

        foreach ((string system, int evaluations) in sharedWalks)
        {
            edges[system] = EdgesOf(sharedEvaluations, evaluations);
        }
    }

    private void RecordEdges(HashSet<string>? systemEdges, ProjectState state)
    {
        if (systemEdges is null)
        {
            return;
        }

        foreach (ProjectPath target in state.References.Targets)
        {
            systemEdges.Add(run.RelativePaths.Of(solutionDirectory, target).Value);
        }
    }

    /// <summary>
    /// Adds one GEN010 per edge that some, but not every, operating system adds: the edge is kept, and the systems that add it are named.
    /// </summary>
    private static void AddOperatingSystemEdges(ReferenceUnion union, Dictionary<string, HashSet<string>> edges, IReadOnlyList<string> systems)
    {
        IEnumerable<string> targets = edges.Values.SelectMany(set => set).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);
        foreach (string target in targets)
        {
            List<string> named = [.. systems.Where(system => edges.TryGetValue(system, out HashSet<string>? set) && set.Contains(target))];
            if (named.Count == 0 || named.Count == edges.Count)
            {
                continue;
            }

            union.Add(new UnresolvedReference(
                target,
                $"exists only under {string.Join(", ", named)}",
                UnresolvedReferenceKind.OperatingSystemEdge));
            union.AddFact(new ReferenceFact(
                Construct: UnresolvedReferenceKind.OperatingSystemEdge,
                File: string.Empty,
                Line: 0,
                Names: [],
                Target: target,
                DimensionName: EvidenceDimension.OperatingSystem,
                DimensionValues: named));
        }
    }

    private bool IsFirst(string system, string configuration, string platform)
    {
        return string.Equals(system, firstSystem, StringComparison.Ordinal)
            && string.Equals(configuration, firstConfiguration, StringComparison.OrdinalIgnoreCase)
            && string.Equals(platform, firstPlatform, StringComparison.OrdinalIgnoreCase);
    }

    private void CountOuter(string system, string configuration, string platform)
    {
        if (use.OperatingSystem && !string.Equals(system, firstSystem, StringComparison.Ordinal))
        {
            run.Dimensions.Count(EvaluationDimension.OperatingSystem);
        }

        if (use.Configuration && !string.Equals(configuration, firstConfiguration, StringComparison.OrdinalIgnoreCase))
        {
            run.Dimensions.Count(EvaluationDimension.Configuration);
        }

        if (use.Platform && !string.Equals(platform, firstPlatform, StringComparison.OrdinalIgnoreCase))
        {
            run.Dimensions.Count(EvaluationDimension.Platform);
        }
    }

    private bool Reserve()
    {
        if (evaluations >= MaxEvaluations)
        {
            return false;
        }

        evaluations++;
        return true;
    }

    private UnresolvedReference LimitFinding()
    {
        return run.Findings.Note(
            solutionDirectory,
            UnresolvedReferenceKind.DimensionLimit,
            source.FullPath,
            line: 0,
            LimitMessage,
            use.Describe(),
            MaxEvaluationsText);
    }
}

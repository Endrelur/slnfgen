using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Evaluates a project once per combination of its enumerated dimensions and unions the references. The order is the operating system,
/// then the configuration, then the platform; each outer evaluation is followed by one inner evaluation per target framework entry.
/// The count is exact: an outer evaluation costs 1, plus the entries of its framework list, and the limit is checked before each one.
/// An edge that some but not every operating system adds is reported once, as GEN010 (information).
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
    private const int MaxEvaluations = 64;
    private static readonly string MaxEvaluationsText = MaxEvaluations.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private const string LimitMessage =
        "the project needs more evaluations for its dimensions ({0}) than the limit of {1}; the first {1} are evaluated and the rest are not";

    private readonly string firstSystem = systems[0];
    private readonly string firstConfiguration = ValueOf(configured, DimensionValues.ConfigurationProperty, DimensionValues.FirstConfiguration);
    private readonly string firstPlatform = ValueOf(configured, DimensionValues.PlatformProperty, DimensionValues.FirstPlatform);
    private readonly Func<ProjectScope, bool> keepsMarks = pass => DimensionUse.KeepsMarks(pass, configured);
    private ProjectScope current = scope;

    // The first evaluation of the project is counted before the walk starts, whether or not the walk reuses it.
    private int evaluations = 1;

    public ProjectReferences Run(ProjectState first, ProjectPath project)
    {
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

    private static string ValueOf(IReadOnlyDictionary<string, string> configuredValues, string name, string fallback)
    {
        return configuredValues.TryGetValue(name, out string? value) ? value : fallback;
    }

    private bool WalkSystems(ReferenceUnion union, ProjectState first, Dictionary<string, HashSet<string>>? edges)
    {
        IReadOnlyList<string> walked = use.OperatingSystem ? systems : [firstSystem];
        foreach (string system in walked)
        {
            HashSet<string>? systemEdges = null;
            if (edges is not null)
            {
                systemEdges = new HashSet<string>(StringComparer.Ordinal);
                edges[system] = systemEdges;
            }

            if (!WalkSystem(union, first, system, systemEdges))
            {
                return false;
            }
        }

        return true;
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
        if (!IsFirst(system, configuration, platform))
        {
            if (!Reserve())
            {
                return false;
            }

            CountOuter(system, configuration, platform);
            outer = passes.Evaluate(
                current.Again(),
                DimensionValues.Combination(configured, system, configuration, platform, framework: null),
                keepsMarks,
                out current);
        }

        RecordEdges(systemEdges, outer);
        bool crossTargeting = FrameworkDimension.IsCrossTargeting(outer.Properties);
        union.Add(outer, crossTargeting);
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

            run.Dimensions.Count(EvaluationDimension.TargetFramework);
            ProjectState inner = passes.Evaluate(
                current.Again(),
                DimensionValues.Combination(configured, system, configuration, platform, framework),
                static _ => false,
                out current);
            RecordEdges(systemEdges, inner);
            union.Add(inner, isOuter: false);
        }

        return true;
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

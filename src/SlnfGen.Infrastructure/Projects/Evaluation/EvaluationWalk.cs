using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Walks the evaluations of a project whose slice reads a dimension, as a solution build does: one outer evaluation for each
/// combination of configuration and platform, and, in the outer evaluation of a multi-target project, one inner evaluation for
/// each framework. The references are the union of the evaluations. The walk stops before the evaluation that would be the 65th,
/// and one finding names the dimensions.
/// </summary>
/// <param name="run">The run, which counts the evaluations per dimension.</param>
/// <param name="passes">The passes of the project.</param>
/// <param name="solutionDirectory">The folder of the solution, which the references are relative to.</param>
/// <param name="configured">The properties that the configuration sets.</param>
/// <param name="use">The dimensions that the slice reads.</param>
/// <param name="source">The project file.</param>
/// <param name="scope">The scope of the first evaluation, which the next evaluations start from.</param>
internal sealed class EvaluationWalk(
    EvaluationRun run,
    EvaluationPasses passes,
    ProjectPath solutionDirectory,
    IReadOnlyDictionary<string, string> configured,
    DimensionUse use,
    SourceFile source,
    ProjectScope scope)
{
    // A hostile or generated list could ask for any number of evaluations; the largest need measured on the corpus is 27.
    private const int MaxEvaluations = 64;
    private static readonly string MaxEvaluationsText = MaxEvaluations.ToString(System.Globalization.CultureInfo.InvariantCulture);
    private const string LimitMessage =
        "the project needs more evaluations for its dimensions ({0}) than the limit of {1}; the first {1} are evaluated and the rest are not";

    private readonly string firstConfiguration = ValueOf(configured, DimensionValues.ConfigurationProperty, DimensionValues.FirstConfiguration);
    private readonly string firstPlatform = ValueOf(configured, DimensionValues.PlatformProperty, DimensionValues.FirstPlatform);
    private readonly Func<ProjectScope, bool> keepsMarks = pass => DimensionUse.KeepsMarks(pass, configured);
    private ProjectScope current = scope;

    // The first evaluation of the project is counted before the walk starts, whether or not the walk reuses it.
    private int evaluations = 1;

    /// <summary>
    /// Walks the evaluations of the project from its first evaluation, which the walk reuses when its values are one of the
    /// combinations.
    /// </summary>
    /// <param name="first">The first evaluation, with the first values of the dimensions.</param>
    /// <param name="project">The project, relative to the solution.</param>
    /// <returns>The references of the project.</returns>
    public ProjectReferences Run(ProjectState first, ProjectPath project)
    {
        ReferenceUnion union = new(run, solutionDirectory);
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
                if (!AddCombination(union, first, configuration, platform))
                {
                    union.Add(LimitFinding());
                    return union.Build(project);
                }
            }
        }

        return union.Build(project);
    }

    private static string ValueOf(IReadOnlyDictionary<string, string> configured, string name, string fallback)
    {
        return configured.TryGetValue(name, out string? value) ? value : fallback;
    }

    /// <summary>
    /// Adds the references of one outer evaluation and of its framework evaluations. Returns false when the limit stops the walk.
    /// </summary>
    private bool AddCombination(ReferenceUnion union, ProjectState first, string configuration, string platform)
    {
        ProjectState outer = first;
        if (!IsFirst(configuration, platform))
        {
            if (!Reserve())
            {
                return false;
            }

            CountOuter(configuration, platform);
            outer = passes.Evaluate(
                current.Again(),
                DimensionValues.Combination(configured, configuration, platform, framework: null),
                keepsMarks,
                out current);
        }

        bool crossTargeting = FrameworkDimension.IsCrossTargeting(outer.Properties);
        union.Add(outer, crossTargeting);
        return !(use.Framework && crossTargeting) || AddFrameworks(union, outer, configuration, platform);
    }

    private bool AddFrameworks(ReferenceUnion union, ProjectState outer, string configuration, string platform)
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
                DimensionValues.Combination(configured, configuration, platform, framework),
                static _ => false,
                out current);
            union.Add(inner, isOuter: false);
        }

        return true;
    }

    private bool IsFirst(string configuration, string platform)
    {
        return string.Equals(configuration, firstConfiguration, StringComparison.OrdinalIgnoreCase)
            && string.Equals(platform, firstPlatform, StringComparison.OrdinalIgnoreCase);
    }

    private void CountOuter(string configuration, string platform)
    {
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

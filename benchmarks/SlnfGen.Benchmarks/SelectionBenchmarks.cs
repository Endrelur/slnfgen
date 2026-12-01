using BenchmarkDotNet.Attributes;
using SlnfGen.Application.Selection;
using SlnfGen.Benchmarks.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using System.Diagnostics.CodeAnalysis;

namespace SlnfGen.Benchmarks;

/// <summary>
/// Measures how long selection takes for each of the four standard filters, and the cost of one glob pattern applied to
/// every project, which is where the exclusion filter spends its time.
/// </summary>
[MemoryDiagnoser]
[SuppressMessage("Design", "CA1515", Justification = "BenchmarkDotNet generates a runner that refers to each benchmark class, so the class must be public.")]
public class SelectionBenchmarks
{
    private const string TestExclusionGlob = "**/*Test*/**";

    private LoadedSolution loaded = null!;
    private SelectionResolver resolver = null!;
    private FilterSpec everything = null!;
    private FilterSpec noTests = null!;
    private FilterSpec oneWithDeps = null!;
    private FilterSpec oneWithoutDeps = null!;

    /// <summary>
    /// Gets or sets the fixture to select from: sdk, roslyn or aspnetcore.
    /// </summary>
    [Params("sdk", "roslyn", "aspnetcore")]
    public string Repo { get; set; } = "sdk";

    /// <summary>
    /// Reads the solution once and prepares the four standard filters over its graph.
    /// </summary>
    [GlobalSetup]
    public void Setup()
    {
        loaded = SolutionLoader.Load(Repo);
        resolver = new SelectionResolver();
        string central = loaded.Fixture.CentralProject;
        List<SelectionRule> testExclusions =
        [
            new SelectionRule(Pattern: TestExclusionGlob, WithDependencies: false),
            new SelectionRule(Pattern: "**/test/**", WithDependencies: false),
        ];
        everything = Filter("everything", include: [], exclude: []);
        noTests = Filter("no-tests", include: [], exclude: testExclusions);
        oneWithDeps = Filter("one-with-deps", [new SelectionRule(central, WithDependencies: true)], []);
        oneWithoutDeps = Filter("one-without-deps", [new SelectionRule(central, WithDependencies: false)], []);
    }

    /// <summary>
    /// Selects every project, the filter with no rules.
    /// </summary>
    /// <returns>The number of selected projects.</returns>
    [Benchmark]
    public int SelectEverything()
    {
        return CountSelected(everything);
    }

    /// <summary>
    /// Selects every project except the test projects, which applies two glob exclusions to every project.
    /// </summary>
    /// <returns>The number of selected projects.</returns>
    [Benchmark]
    public int SelectNoTests()
    {
        return CountSelected(noTests);
    }

    /// <summary>
    /// Selects the central project and its dependencies, which is a closure from one name.
    /// </summary>
    /// <returns>The number of selected projects.</returns>
    [Benchmark]
    public int SelectOneWithDependencies()
    {
        return CountSelected(oneWithDeps);
    }

    /// <summary>
    /// Selects the central project alone, which is a name match with no closure.
    /// </summary>
    /// <returns>The number of selected projects.</returns>
    [Benchmark]
    public int SelectOneWithoutDependencies()
    {
        return CountSelected(oneWithoutDeps);
    }

    /// <summary>
    /// Matches one glob against every project path, one call per project, which is how the selection worked before the batch match.
    /// </summary>
    /// <returns>The number of matching projects.</returns>
    [Benchmark]
    public int GlobMatchEveryProject()
    {
        var matcher = new ProjectPatternMatcher(TestExclusionGlob);
        int matches = 0;
        for (int projectId = 0; projectId < loaded.Graph.Count; projectId++)
        {
            if (matcher.Matches(loaded.Graph.PathOf(projectId)))
            {
                matches++;
            }
        }

        return matches;
    }

    /// <summary>
    /// Matches the same glob against every project in one batch, which is what the selection does now.
    /// </summary>
    /// <returns>The number of matching projects.</returns>
    [Benchmark]
    public int GlobMatchAllProjects()
    {
        var matcher = new ProjectPatternMatcher(TestExclusionGlob);
        return matcher.MatchAll(loaded.Graph).Count;
    }

    private static FilterSpec Filter(
        string name,
        IReadOnlyList<SelectionRule> include,
        IReadOnlyList<SelectionRule> exclude)
    {
        return new FilterSpec(
            Name: name,
            Solution: null,
            Output: new OutputSpec(Directory: null, FileName: null),
            Include: include,
            Exclude: exclude);
    }

    private int CountSelected(FilterSpec filter)
    {
        Result<SelectionResult> selection = resolver.Resolve(filter, loaded.Graph);
        return selection.TryGetValue(out SelectionResult? result) ? result.Projects.Count : -1;
    }
}

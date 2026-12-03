namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The four filters that every repository run generates: everything, no tests, one project with its dependencies, and the same
/// project alone. They exercise the dependency closure and the exclusion path on the same solution.
/// </summary>
internal static class StandardFilters
{
    /// <summary>
    /// The names of the filters, in the order the configuration lists them.
    /// </summary>
    public static readonly IReadOnlyList<string> Names =
    [
        "everything",
        "no-tests",
        "one-with-deps",
        "one-without-deps",
    ];

    private const string OutputFolder = "filters";

    /// <summary>
    /// Builds the filters for one fixture. Test projects are the ones under a folder or file name that contains Test or test.
    /// </summary>
    /// <param name="pin">The pin of the fixture, which names the central project.</param>
    /// <returns>The filters in configuration order.</returns>
    public static IReadOnlyList<FilterSpec> For(FixturePin pin)
    {
        IReadOnlyList<PatternSpec> testExclusions =
        [
            new PatternSpec(Project: "**/*Test*/**", WithDependencies: false),
            new PatternSpec(Project: "**/test/**", WithDependencies: false),
        ];
        return
        [
            Filter("everything", include: null, exclude: null),
            Filter("no-tests", include: null, exclude: testExclusions),
            Filter("one-with-deps", [new PatternSpec(pin.RequireCentralProject(), WithDependencies: true)], exclude: null),
            Filter("one-without-deps", [new PatternSpec(pin.RequireCentralProject(), WithDependencies: false)], exclude: null),
        ];
    }

    private static FilterSpec Filter(
        string name,
        IReadOnlyList<PatternSpec>? include,
        IReadOnlyList<PatternSpec>? exclude)
    {
        return new FilterSpec(
            Name: name,
            Output: new OutputSpec(Directory: OutputFolder),
            Include: include,
            Exclude: exclude);
    }
}

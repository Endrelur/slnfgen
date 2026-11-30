using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Filters;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Compares configurations field by field. Records with collections compare by reference, so tests need these helpers
/// to check that two configurations hold the same values.
/// </summary>
internal static class ConfigAssertions
{
    /// <summary>
    /// Asserts that two configurations hold the same folder, solution, properties and filters.
    /// </summary>
    /// <param name="actual">The configuration read back.</param>
    /// <param name="expected">The configuration that was written.</param>
    public static void ShouldBeSameConfig(SlnfGenConfig actual, SlnfGenConfig expected)
    {
        actual.ConfigDirectory.ShouldBe(expected.ConfigDirectory);
        actual.Solution.ShouldBe(expected.Solution);
        actual.Properties.Select(pair => (pair.Key, pair.Value))
            .ShouldBe(expected.Properties.Select(pair => (pair.Key, pair.Value)));
        actual.Filters.Count.ShouldBe(expected.Filters.Count);
        for (int index = 0; index < expected.Filters.Count; index++)
        {
            ShouldBeSameFilter(actual.Filters[index], expected.Filters[index]);
        }
    }

    /// <summary>
    /// Asserts that two filters hold the same name, solution, output and rules.
    /// </summary>
    /// <param name="actual">The filter read back.</param>
    /// <param name="expected">The filter that was written.</param>
    public static void ShouldBeSameFilter(FilterSpec actual, FilterSpec expected)
    {
        actual.Name.ShouldBe(expected.Name);
        actual.Solution.ShouldBe(expected.Solution);
        actual.Output.ShouldBe(expected.Output);
        actual.Include.ShouldBe(expected.Include.ToArray());
        actual.Exclude.ShouldBe(expected.Exclude.ToArray());
    }

    /// <summary>
    /// Asserts that a configuration holds the values of the example in the configuration format specification.
    /// </summary>
    /// <param name="config">The configuration loaded from the example.</param>
    /// <param name="configDirectory">The folder the example was written to.</param>
    public static void ShouldMatchSpecExample(SlnfGenConfig config, string configDirectory)
    {
        config.ConfigDirectory.ShouldBe(configDirectory);
        config.Solution.ShouldBe("src/MyApp.slnx");
        config.Properties["RepoRoot"].ShouldBe(".");
        config.Filters.Count.ShouldBe(1);
        FilterSpec filter = config.Filters[0];
        filter.Name.ShouldBe("backend");
        filter.Solution.ShouldBeNull();
        filter.Output.ShouldBe(new OutputSpec(Directory: "filters", FileName: "backend.slnf"));
        filter.Include.ShouldBe([
            new SelectionRule(Pattern: "MyApp.Api", WithDependencies: true),
            new SelectionRule(Pattern: "src/Shared/**", WithDependencies: false),
        ]);
        filter.Exclude.ShouldBe([new SelectionRule(Pattern: "**/*.Tests", WithDependencies: false)]);
    }
}

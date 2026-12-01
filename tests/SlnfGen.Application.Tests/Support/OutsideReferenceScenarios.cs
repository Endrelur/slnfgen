using SlnfGen.Contracts.Generate;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds the large solutions of outside references that the finding cap tests use, and runs them.
/// </summary>
internal static class OutsideReferenceScenarios
{
    /// <summary>
    /// Runs the generate use case on a solution of outside references, with a filter that selects every project.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <param name="count">The number of projects, and so of outside references.</param>
    /// <returns>The report of the run.</returns>
    public static GenerationReport Execute(string solutionPath, int count)
    {
        var bench = new GenerateTestBench();
        bench.Solutions.Add(Build(solutionPath, count));
        TestConfig.Use(bench.ConfigLoader, FilterSpecBuilder.Named("Everything").Build());
        return GenerateRuns.Execute(bench);
    }

    /// <summary>
    /// Builds a solution of projects that each reference one project outside the solution.
    /// </summary>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <param name="count">The number of projects, and so of outside references.</param>
    /// <returns>The solution fixture.</returns>
    public static SolutionFixture Build(string solutionPath, int count)
    {
        var fixture = new SolutionFixture(solutionPath);
        for (int index = 0; index < count; index++)
        {
            fixture.WithProject($"P{index}/P{index}.csproj", $"../Outside{index}/Outside{index}.csproj");
        }

        return fixture;
    }
}

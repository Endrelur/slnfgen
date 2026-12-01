using SlnfGen.Application.Selection;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Builds selection scenarios that the selection tests share, so that each test states only the count it needs.
/// </summary>
internal static class SelectionScenarios
{
    /// <summary>
    /// Resolves a filter that includes one project which references a number of projects that the filter excludes.
    /// </summary>
    /// <param name="count">The number of excluded projects that the included project references.</param>
    /// <returns>The selection result.</returns>
    public static SelectionResult IncludedReferencingExcluded(int count)
    {
        const string appPath = "src/App/App.csproj";
        ProjectGraphFixture fixture = new ProjectGraphFixture().WithProject(appPath);
        for (int index = 0; index < count; index++)
        {
            string excludedPath = $"src/Ex{index}/Ex{index}.csproj";
            fixture.WithProject(excludedPath).WithReference(appPath, excludedPath);
        }

        ProjectGraph graph = fixture.Build();
        FilterSpec filter = FilterSpecBuilder.Named("App").Include("App").Exclude("**/Ex*.csproj").Build();
        return ResultAssertions.ValueOf(new SelectionResolver().Resolve(filter, graph));
    }
}

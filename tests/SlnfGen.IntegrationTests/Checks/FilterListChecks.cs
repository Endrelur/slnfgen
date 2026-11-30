using Shouldly;
using SlnfGen.IntegrationTests.Support;

namespace SlnfGen.IntegrationTests.Checks;

/// <summary>
/// Checks the project lists in the filter files that the tool writes: each listed project exists on disk and belongs to the
/// solution, and the files use the separators Visual Studio writes and name each project once.
/// </summary>
internal static class FilterListChecks
{
    /// <summary>
    /// Checks that every project in every filter exists on disk and is listed by the solution, read independently with LINQ to XML.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void ListedProjectsExistAndBelongToTheSolution(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();
        var solution = SolutionProjects.Read(scenario.SolutionPath);

        foreach (FilterOutcome filter in report.Filters)
        {
            AssertFilterListsSolutionProjects(filter, scenario.SolutionPath, solution);
        }
    }

    /// <summary>
    /// Checks that the project paths use backslashes, as Visual Studio writes them, and that no project is listed twice.
    /// </summary>
    /// <param name="repositoryName">The fixture to run against.</param>
    public static void ListedProjectsUseBackslashesAndNameEachProjectOnce(string repositoryName)
    {
        using var scenario = RepositoryScenario.Open(repositoryName);
        GenerateReport report = scenario.ReadGenerateReport();

        foreach (FilterOutcome filter in report.Filters)
        {
            IReadOnlyList<string> projects = SlnfFile.Read(filter.OutputPath).Solution.Projects;
            projects.ShouldAllBe(project => !project.Contains('/'), $"{filter.Name} must use Windows separators");
            projects.Distinct(StringComparer.OrdinalIgnoreCase).Count().ShouldBe(projects.Count);
        }
    }

    private static void AssertFilterListsSolutionProjects(
        FilterOutcome filter,
        string solutionPath,
        SolutionProjects solution)
    {
        var file = SlnfFile.Read(filter.OutputPath);
        string solutionFolder = Path.GetDirectoryName(solutionPath) ?? string.Empty;

        file.ResolveSolutionPath(filter.OutputPath).ShouldBe(Path.GetFullPath(solutionPath));
        file.Solution.Projects.Count.ShouldBe(filter.ProjectCount);
        foreach (string project in file.Solution.Projects)
        {
            string relativePath = project.Replace('\\', '/');
            solution.Contains(relativePath)
                .ShouldBeTrue($"{project} is listed by {filter.Name} but the solution does not list it");
            File.Exists(Path.Combine(solutionFolder, relativePath))
                .ShouldBeTrue($"{project} is listed by {filter.Name} but does not exist on disk");
        }
    }
}

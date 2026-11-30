using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the solution and helpers that the generate use case tests share, so that each test states only what differs.
/// </summary>
internal static class GenerateScenario
{
    public const string SolutionPath = "/repo/src/App.slnx";
    public const string AppPath = "App/App.csproj";
    public const string LibPath = "Lib/Lib.csproj";
    public const string OldPath = "Old/Old.csproj";
    public const string DefaultOutput = "/repo/config/App.slnf";
    public const string LibFullPath = "/repo/src/Lib/Lib.csproj";

    /// <summary>
    /// Registers the App solution, in which the App project references the Lib project.
    /// </summary>
    /// <param name="bench">The bench that answers the reads.</param>
    public static void AddAppSolution(GenerateTestBench bench)
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithProject(AppPath, LibPath).WithProject(LibPath));
    }

    /// <summary>
    /// Makes the configuration hold one filter named App that includes the App project.
    /// </summary>
    /// <param name="bench">The bench whose configuration is set.</param>
    /// <param name="withDependencies">True to include the App project's dependencies in the filter.</param>
    public static void UseAppFilter(GenerateTestBench bench, bool withDependencies)
    {
        AddAppSolution(bench);
        UseAppFilterOnly(bench, withDependencies);
    }

    /// <summary>
    /// Makes the configuration hold one filter named App, without registering any solution.
    /// </summary>
    /// <param name="bench">The bench whose configuration is set.</param>
    /// <param name="withDependencies">True to include the App project's dependencies in the filter.</param>
    public static void UseAppFilterOnly(GenerateTestBench bench, bool withDependencies)
    {
        TestConfig.Use(bench.ConfigLoader, FilterSpecBuilder.Named("App").Include("App", withDependencies).Build());
    }

    /// <summary>
    /// Builds the content the App filter produces when it includes the App project with its dependencies.
    /// </summary>
    /// <returns>The filter content with the App and Lib projects.</returns>
    public static SolutionFilter AppAndLibFilter()
    {
        return Filter("../src/App.slnx", AppPath, LibPath);
    }

    /// <summary>
    /// Builds the content of a filter file from project paths.
    /// </summary>
    /// <param name="solutionPath">The solution path the file stores.</param>
    /// <param name="projects">The project paths the file lists.</param>
    /// <returns>The filter content.</returns>
    public static SolutionFilter Filter(string solutionPath, params string[] projects)
    {
        return SolutionFilter.Create(solutionPath, projects.Select(ProjectPath.From));
    }

    /// <summary>
    /// Lists the project paths of a filter as text.
    /// </summary>
    /// <param name="filter">The filter content.</param>
    /// <returns>The project paths in filter order.</returns>
    public static string[] ProjectPaths(SolutionFilter filter)
    {
        return filter.Projects.Select(project => project.Value).ToArray();
    }

    /// <summary>
    /// Registers the App solution and two filters, where the first filter's file cannot be written.
    /// </summary>
    /// <param name="bench">The bench that answers the reads and the writes.</param>
    /// <param name="message">The message of the write failure.</param>
    public static void UseTwoFiltersWhereFirstWriteFails(GenerateTestBench bench, string message)
    {
        const string firstOutput = "/repo/config/Alpha.slnf";
        AddAppSolution(bench);
        var error = new Error(Code: ErrorCode.OutputWriteFailed, Message: message, Path: firstOutput);
        bench.Files.FailWriteTo(firstOutput, error);
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("Alpha").Include("App").Build(),
            FilterSpecBuilder.Named("Beta").Include("App").Build());
    }

    /// <summary>
    /// Places an existing App filter file on disk that the store cannot read.
    /// </summary>
    /// <param name="bench">The bench that answers the reads.</param>
    /// <param name="message">The message of the read failure.</param>
    public static void StoreUnreadableDefaultFile(GenerateTestBench bench, string message)
    {
        bench.Files.StoreUnreadable(
            DefaultOutput,
            new Error(Code: ErrorCode.Unexpected, Message: message, Path: DefaultOutput));
    }

    /// <summary>
    /// Builds a solution of twenty projects, each referencing the next and the one after the next, with one outside
    /// reference, one unresolved reference and one unreadable project, so that parallel reads have real work to do.
    /// </summary>
    /// <returns>The solution fixture.</returns>
    public static SolutionFixture LargeSolution()
    {
        const int projectCount = 20;
        var fixture = new SolutionFixture(SolutionPath);
        for (int index = 0; index < projectCount; index++)
        {
            fixture.WithProject(ProjectFile(index), ProjectFile(index + 1), ProjectFile(index + 3));
        }

        return fixture;
    }

    private static string ProjectFile(int index)
    {
        int wrapped = index % 20;
        return $"P{wrapped}/P{wrapped}.csproj";
    }
}

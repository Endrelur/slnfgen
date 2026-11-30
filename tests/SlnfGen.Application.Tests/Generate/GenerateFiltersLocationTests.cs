using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Contracts.Generate;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersLocationTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_SingleFilterWithDependencies_WritesClosureToDefaultFile()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: true);

        GenerationReport report = GenerateRuns.Execute(bench);

        GenerateRuns.WrittenPath(bench).ShouldBe(GenerateScenario.DefaultOutput);
        GenerateRuns.WrittenSolutionPath(bench).ShouldBe("../src/App.slnx");
        GenerateRuns.WrittenProjects(bench).ShouldBe([GenerateScenario.AppPath, GenerateScenario.LibPath]);
        report.Filters.Single().ProjectCount.ShouldBe(2);
    }

    [Fact]
    public void Execute_FilterWithoutOwnSolution_ReadsConfigurationSolution()
    {
        GenerateScenario.UseAppFilter(bench, withDependencies: false);

        GenerateRuns.Execute(bench);

        ReadCalls.ShouldHaveReadSolution(bench, GenerateScenario.SolutionPath, times: 1);
    }

    [Fact]
    public void Execute_FilterWithOwnSolution_ReadsThatSolutionAndWritesItsRelativePath()
    {
        GenerateScenario.AddAppSolution(bench);
        bench.Solutions.Add(new SolutionFixture("/repo/services/Api.slnx").WithProject("Api/Api.csproj"));
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("Api").ForSolution("../services/Api.slnx").Include("Api").Build());

        GenerateRuns.Execute(bench);

        ReadCalls.ShouldHaveReadSolution(bench, "/repo/services/Api.slnx", times: 1);
        GenerateRuns.WrittenSolutionPath(bench).ShouldBe("../services/Api.slnx");
        GenerateRuns.WrittenProjects(bench).ShouldBe(["Api/Api.csproj"]);
    }

    [Fact]
    public void Execute_OutputDirectoryAndFileNameOverrides_WritesToThatFile()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("App")
                .Include("App")
                .WritingTo(directory: "filters", fileName: "api.slnf")
                .Build());

        GenerateRuns.Execute(bench);

        GenerateRuns.WrittenPath(bench).ShouldBe("/repo/config/filters/api.slnf");
        GenerateRuns.WrittenSolutionPath(bench).ShouldBe("../../src/App.slnx");
    }

    [Fact]
    public void Execute_OutputDirectoryOnly_KeepsFileNameFromFilterName()
    {
        GenerateScenario.AddAppSolution(bench);
        TestConfig.Use(
            bench.ConfigLoader,
            FilterSpecBuilder.Named("Backend").Include("App").WritingTo(directory: "filters").Build());

        GenerateRuns.Execute(bench);

        GenerateRuns.WrittenPath(bench).ShouldBe("/repo/config/filters/Backend.slnf");
    }
}

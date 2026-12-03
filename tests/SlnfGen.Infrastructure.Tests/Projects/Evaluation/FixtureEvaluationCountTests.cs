using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using System.Xml.Linq;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Pins the number of evaluations on the pinned fixtures: the passes, and the evaluations that each dimension adds (the
/// target framework, the configuration, the platform and the operating system). The operating-system evaluations (accuracy-gaps T3)
/// come from the root Directory.Build.props of aspnetcore, which reads IsOSPlatform, so every one of its projects is walked for each system. A change of the engine that evaluates more, or less, shows here as a number, not as a wall time.
/// </summary>
[Trait("Category", "Integration")]
public sealed class FixtureEvaluationCountTests(ITestOutputHelper output)
{
    private const string FixturesFolderVariable = "SLNFGEN_FIXTURES_DIR";

    [Theory]
    [InlineData("sdk", "sdk.slnx", false, 265, 7, 0, 0, 12)]
    [InlineData("roslyn", "Roslyn.slnx", false, 552, 38, 1, 0, 8)]
    [InlineData("aspnetcore", "AspNetCore.slnx", true, 2213, 273, 3, 0, 1196)]
    public void Fixture_IsEvaluatedThePinnedNumberOfTimes(
        string fixture,
        string solutionFile,
        bool setsRepoRoot,
        int passes,
        int frameworkEvaluations,
        int configurationEvaluations,
        int platformEvaluations,
        int operatingSystemEvaluations)
    {
        string? folder = Environment.GetEnvironmentVariable(FixturesFolderVariable);
        string solution = Path.Combine(folder ?? string.Empty, fixture, solutionFile);
        if (string.IsNullOrWhiteSpace(folder) || !File.Exists(solution))
        {
            Assert.Skip($"set {FixturesFolderVariable} and run scripts/fetch-fixtures.sh {fixture}");
        }

        string solutionFolder = Path.GetDirectoryName(solution)!;
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase);
        if (setsRepoRoot)
        {
            properties["RepoRoot"] = solutionFolder + Path.DirectorySeparatorChar;
        }

        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);
        List<string> projects = ProjectsOf(solution);
        int multiTarget = 0;
        int largest = 1;
        foreach (string project in projects)
        {
            int before = run.Dimensions.Of(EvaluationDimension.TargetFramework);
            reader.Read(new ProjectReadRequest(
                SolutionDirectory: solutionFolder,
                Project: ProjectPath.From(project),
                Properties: properties));
            int evaluations = 1 + run.Dimensions.Of(EvaluationDimension.TargetFramework) - before;
            multiTarget += evaluations > 1 ? 1 : 0;
            largest = Math.Max(largest, evaluations);
        }

        int measuredFrameworks = run.Dimensions.Of(EvaluationDimension.TargetFramework);
        int measuredConfigurations = run.Dimensions.Of(EvaluationDimension.Configuration);
        int measuredPlatforms = run.Dimensions.Of(EvaluationDimension.Platform);
        int measuredSystems = run.Dimensions.Of(EvaluationDimension.OperatingSystem);
        output.WriteLine($"{fixture}: {projects.Count} projects, passes {run.PassCount}, target-framework evaluations "
            + $"{measuredFrameworks}, configuration evaluations {measuredConfigurations}, platform evaluations {measuredPlatforms}, "
            + $"operating-system evaluations {measuredSystems}, {multiTarget} projects evaluated per framework, "
            + $"at most {largest} evaluations for one project");
        run.PassCount.ShouldBe(passes);
        measuredFrameworks.ShouldBe(frameworkEvaluations);
        measuredConfigurations.ShouldBe(configurationEvaluations);
        measuredPlatforms.ShouldBe(platformEvaluations);
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(operatingSystemEvaluations);
    }

    private static List<string> ProjectsOf(string solution)
    {
        return [.. XDocument.Load(solution)
            .Descendants("Project")
            .Select(element => (string?)element.Attribute("Path"))
            .OfType<string>()
            .Select(path => path.Replace('\\', '/'))];
    }
}

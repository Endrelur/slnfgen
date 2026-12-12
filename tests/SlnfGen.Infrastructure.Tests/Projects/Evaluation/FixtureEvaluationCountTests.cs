using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using System.Xml.Linq;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Pins the number of evaluations on the pinned fixtures: the passes, the evaluations that each dimension adds (the target framework,
/// the configuration, the platform and the operating system), and the evaluations of the other operating systems that the first
/// system's evaluation answers. The root Directory.Build.props of aspnetcore reads IsOSPlatform, so every one of its projects reads the
/// operating system; the systems differ only in values that change no reference, so each project is evaluated once and the other two
/// systems share it. A change of the engine that evaluates more, or less, shows here as a number, not as a wall time.
///
/// The conditions and values evaluated for the other systems are logged, not pinned: they are not derivable from the structure of a
/// fixture of this size. What is asserted instead is that every project gets at least one pass; SharedOperatingSystemTests asserts that
/// that work does not grow with the number of projects.
/// </summary>
[Trait("Category", "Integration")]
public sealed class FixtureEvaluationCountTests(ITestOutputHelper output)
{
    private const string FixturesFolderVariable = "SLNFGEN_FIXTURES_DIR";

    [Theory]
    [InlineData("sdk", "sdk.slnx", false, 263, 7, 0, 0, 10, 2)]
    [InlineData("roslyn", "Roslyn.slnx", false, 534, 28, 1, 0, 0, 18)]
    // aspnetcore: eng/targets/ResolveIisReferences.targets (imported for every project) has ProjectReference Include="@(NativeProjectReference)",
    // whose items three projects declare under UseIisNativeAssets (which reads TargetOsName). The pass applies list items only when a
    // reference that reads the list is applied, and no such reference is applied here, so no list condition is read, the systems stay
    // shared, and the counts are those before named lists were added.
    [InlineData("aspnetcore", "AspNetCore.slnx", true, 835, 91, 1, 0, 0, 1378)]
    public void Fixture_IsEvaluatedThePinnedNumberOfTimes(
        string fixture,
        string solutionFile,
        bool setsRepoRoot,
        int passes,
        int frameworkEvaluations,
        int configurationEvaluations,
        int platformEvaluations,
        int operatingSystemEvaluations,
        int sharedSystemEvaluations)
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
        int measuredShared = run.Dimensions.Of(EvaluationDimension.SharedOperatingSystem);
        output.WriteLine($"{fixture}: {projects.Count} projects, passes {run.PassCount}, target-framework evaluations "
            + $"{measuredFrameworks}, configuration evaluations {measuredConfigurations}, platform evaluations {measuredPlatforms}, "
            + $"operating-system evaluations {measuredSystems}, shared operating-system evaluations {measuredShared}, "
            + $"conditions and values evaluated for the other systems {run.SystemViewEvaluations}, {multiTarget} projects evaluated per framework, "
            + $"at most {largest} evaluations for one project");
        run.PassCount.ShouldBe(passes);
        measuredFrameworks.ShouldBe(frameworkEvaluations);
        measuredConfigurations.ShouldBe(configurationEvaluations);
        measuredPlatforms.ShouldBe(platformEvaluations);
        measuredSystems.ShouldBe(operatingSystemEvaluations);
        measuredShared.ShouldBe(sharedSystemEvaluations);
        run.PassCount.ShouldBeGreaterThanOrEqualTo(projects.Count, "every project gets one pass");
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

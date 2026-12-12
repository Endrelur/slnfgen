using Shouldly;
using SlnfGen.IntegrationTests.Support;
using Xunit;

namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// Compares the closures that slnfgen writes with the MSBuild ground truth on the sampled projects of the pinned repositories.
/// garnet and iot must match exactly. aspnetcore must reach 90% of the ground-truth projects, and any extra project must be one
/// of the documented allowed extras. The recorded aspnetcore case with RepoRoot and TargetFramework prints its share and asserts
/// nothing, because that share is not yet measured on other machines.
/// </summary>
[Trait("Category", "Integration")]
public sealed class AccuracyIntegrationTests
{
    private const double RequiredAspNetCoreShare = 0.90;
    private const string AspNetCore = "aspnetcore";
    private const string TargetFrameworkProperty = "TargetFramework";
    private const string TargetFrameworkValue = "net10.0";

    /// <summary>
    /// The extra projects that the aspnetcore test allows, each as "repository|project path". The list is empty because the
    /// measured runs produce no extra project outside the documented cases; a new entry needs a reason next to it.
    /// </summary>
    private static readonly string[] AllowedExtras = [];

    /// <summary>
    /// Checks that every garnet closure matches MSBuild with no extra project.
    /// </summary>
    [Fact]
    public void Garnet_FindsEveryMSBuildProjectWithNoExtra()
    {
        AssertExact("garnet");
    }

    /// <summary>
    /// Checks that every iot closure matches MSBuild with no extra project. The solution is generated, and its in-file wildcard is
    /// expanded.
    /// </summary>
    [Fact]
    public void Iot_FindsEveryMSBuildProjectWithNoExtra()
    {
        AssertExact("iot");
    }

    /// <summary>
    /// Checks that at least 90% of the aspnetcore ground-truth projects are found, with the RepoRoot property, and that every extra
    /// project is allowed.
    /// </summary>
    [Fact]
    public void AspNetCore_FindsAtLeastNinetyPercent_AndNoUnallowedExtra()
    {
        RequireTools();
        RepositoryAccuracy accuracy = AccuracyMeasurement.Measure(AspNetCore, stubMissingImports: true);
        Console.WriteLine(Describe(accuracy));

        RequireSampled(accuracy);
        accuracy.AffectedCount.ShouldBeGreaterThan(0, "no affected sample was measured, so the share would be vacuous");
        accuracy.AffectedShare.ShouldBeGreaterThanOrEqualTo(RequiredAspNetCoreShare, Details(accuracy));
        var unexpected = Extras(accuracy).Where(extra => !AllowedExtras.Contains(extra, StringComparer.Ordinal)).ToList();
        unexpected.ShouldBeEmpty(Details(accuracy));
    }

    /// <summary>
    /// Records the aspnetcore share with RepoRoot and TargetFramework set, and checks it with the aspnetcore floor of the spec
    /// (scenario 71: at least 90% of the affected samples). The measurement must cover every listed sample and must not be vacuous:
    /// a run that measures no affected sample has no share to check.
    /// </summary>
    [Fact]
    public void AspNetCore_WithRepoRootAndTargetFramework_RecordsTheShare()
    {
        RequireTools();
        var extras = new Dictionary<string, string>(StringComparer.Ordinal) { [TargetFrameworkProperty] = TargetFrameworkValue };
        RepositoryAccuracy accuracy = AccuracyMeasurement.Measure(AspNetCore, extras, stubMissingImports: true);
        Console.WriteLine("Recorded with TargetFramework=" + TargetFrameworkValue + ": " + Describe(accuracy));

        RequireSampled(accuracy);
        accuracy.AffectedCount.ShouldBeGreaterThan(0, "no affected sample was measured, so the share would be vacuous");
        accuracy.AffectedShare.ShouldBeGreaterThanOrEqualTo(RequiredAspNetCoreShare, Details(accuracy));
    }

    private static void AssertExact(string repository)
    {
        RequireTools();
        RepositoryAccuracy accuracy = AccuracyMeasurement.Measure(repository);
        Console.WriteLine(Describe(accuracy));

        RequireSampled(accuracy);
        accuracy.TruthCount.ShouldBeGreaterThan(0, "no ground-truth project was measured, so the match would be vacuous");
        accuracy.Found.ShouldBe(accuracy.TruthCount, Details(accuracy));
        accuracy.Missed.ShouldBe(0, Details(accuracy));
        accuracy.Extra.ShouldBe(0, Details(accuracy));
    }

    /// <summary>
    /// Checks that the measurement covered every sample that docs/data/accuracy-samples.json lists for the repository, so that
    /// a sample cannot drop out of the comparison unnoticed.
    /// </summary>
    /// <param name="accuracy">The measured accuracy.</param>
    private static void RequireSampled(RepositoryAccuracy accuracy)
    {
        int listed = AccuracySamples.Of(accuracy.Repository).Samples.Count;
        accuracy.Samples.Count.ShouldBe(listed, $"every sample of {accuracy.Repository} in accuracy-samples.json must be measured");
    }

    /// <summary>
    /// Skips a test when a tool is missing on a developer machine. On a continuous integration runner the same gap is a failure,
    /// because the accuracy would then go unchecked.
    /// </summary>
    private static void Require(string reason)
    {
        if (IsContinuousIntegration())
        {
            Assert.Fail(reason + " On continuous integration this is a failure, not a skip.");
        }

        Assert.Skip(reason);
    }

    private static bool IsContinuousIntegration()
    {
        return !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CI"))
            || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("GITHUB_ACTIONS"));
    }

    private static void RequireTools()
    {
        if (!DotnetSdk.IsAvailable())
        {
            Require("dotnet is not on PATH, and the accuracy tests need the .NET SDK to evaluate projects.");
        }

        if (!MsBuildOracle.IsAvailable())
        {
            Require("python3 is not on PATH, and the accuracy tests run scripts/msbuild_closure.py with it.");
        }
    }

    private static IEnumerable<string> Extras(RepositoryAccuracy accuracy)
    {
        return accuracy.Samples.SelectMany(sample => sample.Extra.Select(project => accuracy.Repository + "|" + project));
    }

    private static string Describe(RepositoryAccuracy accuracy)
    {
        return $"accuracy {accuracy.Repository}: ground truth {accuracy.TruthCount}, found {accuracy.Found}, "
            + $"missed {accuracy.Missed}, extra {accuracy.Extra}, share {accuracy.Share:P1} over {accuracy.Samples.Count} "
            + $"samples; affected samples {accuracy.AffectedShare:P1} over {accuracy.AffectedCount}";
    }

    private static string Details(RepositoryAccuracy accuracy)
    {
        var lines = new List<string> { Describe(accuracy) };
        foreach (SampleComparison sample in accuracy.Samples.Where(sample => sample.Missed.Count > 0 || sample.Extra.Count > 0))
        {
            string missed = string.Join(", ", sample.Missed);
            string extra = string.Join(", ", sample.Extra);
            lines.Add($"  {sample.Project} ({sample.Kind}): missed [{missed}]; extra [{extra}]");
        }

        return string.Join(Environment.NewLine, lines);
    }
}

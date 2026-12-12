using Shouldly;
using Xunit;

namespace SlnfGen.IntegrationTests.Accuracy;

/// <summary>
/// Checks the shares of a repository's accuracy. A share over nothing is zero, so that a repository that has no ground truth
/// in its affected samples cannot pass a criterion by being empty.
/// </summary>
public sealed class RepositoryAccuracyTests
{
    [Fact]
    public void Share_WithNoGroundTruth_IsZero()
    {
        var accuracy = new RepositoryAccuracy("empty", []);

        accuracy.Share.ShouldBe(0.0);
        accuracy.AffectedShare.ShouldBe(0.0);
        accuracy.AffectedCount.ShouldBe(0);
    }

    [Fact]
    public void AffectedShare_WithOnlyControlSamples_IsZero()
    {
        var control = new SampleComparison(
            Project: "src/A/A.csproj",
            Kind: "control",
            TruthCount: 3,
            Matched: ["a", "b", "c"],
            Missed: [],
            Extra: []);
        var accuracy = new RepositoryAccuracy("controls", [control]);

        accuracy.AffectedCount.ShouldBe(0);
        accuracy.AffectedShare.ShouldBe(0.0);
        accuracy.Share.ShouldBe(1.0);
    }
}

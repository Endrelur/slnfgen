using Shouldly;
using SlnfGen.Application.Update;
using SlnfGen.Contracts.Update;
using SlnfGen.Domain.Versions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Update;

/// <summary>
/// Checks which outcome an update run has, for each combination of the running version, the release and the options.
/// </summary>
public sealed class UpdateDeciderTests
{
    [Theory]
    [InlineData("0.1.0", "0.2.0", false, false, UpdateOutcome.Updated)]
    [InlineData("0.1.0", "0.2.0", false, true, UpdateOutcome.UpdateAvailable)]
    [InlineData("0.2.0", "0.2.0", false, false, UpdateOutcome.UpToDate)]
    [InlineData("0.3.0", "0.2.0", false, false, UpdateOutcome.UpToDate)]
    [InlineData("0.2.0", "0.1.0", true, false, UpdateOutcome.Downgraded)]
    [InlineData("0.2.0", "0.1.0", true, true, UpdateOutcome.DowngradeAvailable)]
    [InlineData("0.2.0", "0.2.0", true, false, UpdateOutcome.UpToDate)]
    [InlineData("0.2.0", "0.3.0-rc.1", true, false, UpdateOutcome.Updated)]
    [InlineData("0.2.0", "0.2.0-rc.1", true, false, UpdateOutcome.Downgraded)]
    public void Decide_GivesTheOutcomeOfTheRun(
        string current,
        string target,
        bool explicitTarget,
        bool checkOnly,
        UpdateOutcome expected)
    {
        SemanticVersion currentVersion = Parse(current);
        SemanticVersion targetVersion = Parse(target);

        UpdateDecider.Decide(currentVersion, targetVersion, explicitTarget, checkOnly).ShouldBe(expected);
    }

    private static SemanticVersion Parse(string text)
    {
        return ResultAssertions.ValueOf(SemanticVersion.Parse(text));
    }
}

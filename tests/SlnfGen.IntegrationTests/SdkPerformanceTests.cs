using SlnfGen.IntegrationTests.Performance;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the generate pipeline in process on the pinned sdk fixture, and checks it against the regression budget.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "sdk")]
[Collection(PerformanceGroup.Name)]
public sealed class SdkPerformanceTests
{
    [Fact]
    public void GenerateRun_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("sdk", RegressionBudget.SingleThreadWorkers);
    }

    [Fact]
    public void GenerateRunWithParallelReading_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("sdk", RegressionBudget.ParallelWorkers);
    }

    [Fact]
    public void GenerateRunWithEvidence_StaysWithinTheEvidenceBudget()
    {
        GenerateBudgetChecks.StaysWithinEvidenceBudget("sdk", RegressionBudget.SingleThreadWorkers);
    }

    [Fact]
    public void GenerateRunWithEvidenceAndParallelReading_StaysWithinTheEvidenceBudget()
    {
        GenerateBudgetChecks.StaysWithinEvidenceBudget("sdk", RegressionBudget.ParallelWorkers);
    }
}

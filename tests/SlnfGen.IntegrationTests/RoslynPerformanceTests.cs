using SlnfGen.IntegrationTests.Performance;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the generate pipeline in process on the pinned roslyn fixture, and checks it against the regression budget.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "roslyn")]
[Collection(PerformanceGroup.Name)]
public sealed class RoslynPerformanceTests
{
    [Fact]
    public void GenerateRun_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("roslyn", RegressionBudget.SingleThreadWorkers);
    }

    [Fact]
    public void GenerateRunWithParallelReading_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("roslyn", RegressionBudget.ParallelWorkers);
    }

    [Fact]
    public void GenerateRunWithEvidence_StaysWithinTheEvidenceBudget()
    {
        GenerateBudgetChecks.StaysWithinEvidenceBudget("roslyn", RegressionBudget.SingleThreadWorkers);
    }

    [Fact]
    public void GenerateRunWithEvidenceAndParallelReading_StaysWithinTheEvidenceBudget()
    {
        GenerateBudgetChecks.StaysWithinEvidenceBudget("roslyn", RegressionBudget.ParallelWorkers);
    }
}

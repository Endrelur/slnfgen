using SlnfGen.IntegrationTests.Performance;
using Xunit;

namespace SlnfGen.IntegrationTests;

/// <summary>
/// Runs the generate pipeline in process on the pinned aspnetcore fixture, and checks it against the regression budget.
/// </summary>
[Trait("Category", "Integration")]
[Trait("Repo", "aspnetcore")]
[Collection(PerformanceGroup.Name)]
public sealed class AspNetCorePerformanceTests
{
    [Fact]
    public void GenerateRun_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("aspnetcore", RegressionBudget.SingleThreadWorkers);
    }

    [Fact]
    public void GenerateRunWithParallelReading_StaysWithinTheRecordedBudget()
    {
        GenerateBudgetChecks.StaysWithinBudget("aspnetcore", RegressionBudget.ParallelWorkers);
    }
}

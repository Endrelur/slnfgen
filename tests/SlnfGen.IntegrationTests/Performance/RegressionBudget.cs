namespace SlnfGen.IntegrationTests.Performance;

/// <summary>
/// The limits that a generate run must stay within, relative to the baseline recorded in fixtures.json. Allocation is
/// stable from one run to the next, so its limit is tight. Wall time varies on shared CI runners, so its limit is coarse.
/// </summary>
internal static class RegressionBudget
{
    /// <summary>
    /// The factor on the baseline allocated bytes: a run may allocate a quarter more than the baseline.
    /// </summary>
    public const double AllocationFactor = 1.25;

    /// <summary>
    /// The factor on the baseline wall time. It is coarse on purpose: a shared runner can be three times slower than a quiet
    /// desktop without any change in the code.
    /// </summary>
    public const double TimeFactor = 3.0;

    /// <summary>
    /// The factor on the lean allocation limit for a run that collects the evidence of its findings, as a run with a JSON report
    /// does: the evidence may cost a tenth more. Measured lean on aspnetcore (Debug, each guard in its own process, median of
    /// three medians of five runs): 63.8 MB single-thread and 64.2 MB with four workers, so a run with evidence may allocate
    /// 70.2 MB and 70.6 MB there. The guard applies the factor to the lean limit, the baseline times the allocation factor.
    /// </summary>
    public const double EvidenceAllocationFactor = 1.10;

    /// <summary>
    /// The wall time that a run which collects evidence may take on top of the lean limit. Measured lean on aspnetcore: 403 ms
    /// single-thread and 178 ms with four workers, so a run with evidence may take 428 ms and 203 ms there; the guard adds the
    /// allowance to the lean limit, the baseline times the time factor.
    /// </summary>
    public const double EvidenceWallAllowanceMilliseconds = 25.0;

    /// <summary>
    /// The number of runs before measuring, so that the JIT has compiled the pipeline and the filter files exist.
    /// </summary>
    public const int WarmUpRuns = 2;

    /// <summary>
    /// The number of recorded runs; the limits compare their medians.
    /// </summary>
    public const int MeasuredRuns = 5;

    /// <summary>
    /// The number of project reading workers of the single-thread guard, which is the default of the tool.
    /// </summary>
    public const int SingleThreadWorkers = 1;

    /// <summary>
    /// The number of project reading workers of the parallel guard, which exercises the parallel reading path.
    /// </summary>
    public const int ParallelWorkers = 4;
}

namespace SlnfGen.IntegrationTests.Support;

/// <summary>
/// The recorded baseline of one fixture's generate run, as fixtures.json states it: the machine it was measured on and the
/// allocated bytes and wall time of one in-process run.
/// </summary>
/// <param name="Machine">A description of the machine, the runtime and the SDK the baseline came from.</param>
/// <param name="AllocatedBytes">The median bytes allocated on the test thread by one run.</param>
/// <param name="WallMilliseconds">The median wall time of one run, in milliseconds.</param>
internal sealed record FixturePerformance(string Machine, long AllocatedBytes, double WallMilliseconds);

using NSubstitute;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Checks how often the solution reader substitute was called, so that tests can state which reads a run made.
/// </summary>
internal static class ReadCalls
{
    /// <summary>
    /// Asserts that the solution reader was asked for a solution exactly the given number of times.
    /// </summary>
    /// <param name="bench">The bench whose reader is checked.</param>
    /// <param name="solutionPath">The full path of the solution.</param>
    /// <param name="times">The expected number of reads.</param>
    public static void ShouldHaveReadSolution(GenerateTestBench bench, string solutionPath, int times)
    {
        bench.SolutionReader.Received(times).Read(solutionPath);
    }

    /// <summary>
    /// Asserts that the solution reader was never asked for a solution.
    /// </summary>
    /// <param name="bench">The bench whose reader is checked.</param>
    public static void ShouldNotHaveReadAnySolution(GenerateTestBench bench)
    {
        bench.SolutionReader.DidNotReceive().Read(Arg.Any<string>());
    }
}

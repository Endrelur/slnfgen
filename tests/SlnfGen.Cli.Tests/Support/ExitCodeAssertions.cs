using Shouldly;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Asserts that a command run ended with a failure exit code, without fixing the exact code that the validation path uses.
/// </summary>
internal static class ExitCodeAssertions
{
    /// <summary>
    /// Asserts that the run ended with any code other than success.
    /// </summary>
    /// <param name="result">The result of the run.</param>
    public static void Fail(CliRunResult result)
    {
        result.ExitCode.ShouldNotBe(0);
    }
}

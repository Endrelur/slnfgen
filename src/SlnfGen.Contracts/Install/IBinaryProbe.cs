using SlnfGen.Domain.Results;

namespace SlnfGen.Contracts.Install;

/// <summary>
/// Runs a new executable with <c>--version</c> before it replaces the installed one, so that a program that does not run on
/// this machine is never installed. It reports what the program printed, and the caller decides whether that is the version
/// that the release promised.
/// </summary>
public interface IBinaryProbe
{
    /// <summary>
    /// Runs the executable with <c>--version</c> and returns what it printed, without the surrounding white space.
    /// </summary>
    /// <param name="executablePath">The executable to run.</param>
    /// <returns>The printed text, or a failure that says why the program did not run to the end.</returns>
    Result<string> ReadVersionOutput(string executablePath);
}

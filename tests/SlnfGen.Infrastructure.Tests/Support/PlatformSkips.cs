using Xunit;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Skips a test with a reason on a platform where it cannot run, so that the result shows the test as skipped and not as passed.
/// </summary>
internal static class PlatformSkips
{
    /// <summary>
    /// Skips the test with the reason when the test runs on Windows.
    /// </summary>
    /// <param name="reason">Why the test cannot run on Windows.</param>
    public static void SkipOnWindows(string reason)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip(reason);
        }
    }
}

using SlnfGen.Contracts.Releases;
using SlnfGen.Infrastructure.Probes;

namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Builds the release feed that the update command uses in a real run: an HTTP client with a 30 second limit per request
/// that does not follow redirects by itself, the total deadlines of <see cref="ReleaseDeadlines.Standard"/>, and a user
/// agent that names the version of slnfgen.
/// </summary>
internal static class ReleaseFeeds
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Creates the feed that reads the real release server, or the address that the environment variable names.
    /// </summary>
    /// <returns>The feed. It owns its HTTP client and releases it when it is disposed.</returns>
    public static IReleaseFeed CreateSystemFeed()
    {
        return new HttpReleaseFeed(
            createClient: () => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }) { Timeout = RequestTimeout },
            variables: new SystemEnvironmentVariables(),
            temporaryDirectory: Path.GetTempPath(),
            userAgent: $"slnfgen/{ReadVersion()}",
            deadlines: ReleaseDeadlines.Standard);
    }

    private static string ReadVersion()
    {
        Version? version = typeof(ReleaseFeeds).Assembly.GetName().Version;
        return version?.ToString(3) ?? "unknown";
    }
}

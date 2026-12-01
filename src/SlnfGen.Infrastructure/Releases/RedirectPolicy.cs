namespace SlnfGen.Infrastructure.Releases;

/// <summary>
/// Decides whether a redirect of a release download may be followed. The default base may redirect only to the GitHub hosts
/// over https. An overridden base may redirect only to its own host, over https, or over http when the base itself is http.
/// </summary>
internal static class RedirectPolicy
{
    private static readonly string[] GitHubHosts =
    [
        "github.com",
        "objects.githubusercontent.com",
        "release-assets.githubusercontent.com",
    ];

    /// <summary>
    /// Checks whether a redirect target may be followed.
    /// </summary>
    /// <param name="target">The address the server redirects to.</param>
    /// <param name="releaseBase">The release base address of the run.</param>
    /// <returns>True when the redirect may be followed.</returns>
    public static bool IsAllowed(Uri target, ReleaseBase releaseBase)
    {
        if (releaseBase.IsOverridden)
        {
            return IsSameHostAsBase(target, releaseBase.Root);
        }

        return string.Equals(target.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            && GitHubHosts.Any(host => string.Equals(host, target.Host, StringComparison.Ordinal));
    }

    private static bool IsSameHostAsBase(Uri target, Uri root)
    {
        bool sameHost = string.Equals(target.Host, root.Host, StringComparison.Ordinal) && target.Port == root.Port;
        bool targetIsHttps = string.Equals(target.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal);
        bool targetIsHttp = string.Equals(target.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal);
        bool baseIsHttp = string.Equals(root.Scheme, Uri.UriSchemeHttp, StringComparison.Ordinal);
        bool schemeAllowed = targetIsHttps || (targetIsHttp && baseIsHttp);
        return sameHost && schemeAllowed;
    }
}

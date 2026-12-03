using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Shows the address of a web site entry without what may be secret: the user info, the query and the fragment (security review
/// F11). The text is cut by hand, not parsed, so an address that a URI parser rejects is shown the same way.
/// </summary>
internal static class WebAddress
{
    private const string Separator = "://";

    /// <summary>
    /// Gets the scheme, host, port and path of an address, as written, shortened for a finding.
    /// </summary>
    /// <param name="address">The address as the solution writes it.</param>
    /// <returns>The address without user info, query and fragment.</returns>
    public static string Shown(string address)
    {
        int start = address.IndexOf(Separator, StringComparison.Ordinal);
        if (start < 0)
        {
            return ReferenceText.Shorten(address);
        }

        string scheme = address[..start];
        string rest = address[(start + Separator.Length)..];
        int end = rest.IndexOfAny(['?', '#']);
        string location = end < 0 ? rest : rest[..end];
        int pathStart = location.IndexOf('/', StringComparison.Ordinal);
        string authority = pathStart < 0 ? location : location[..pathStart];
        string path = pathStart < 0 ? string.Empty : location[pathStart..];
        int userInfoEnd = authority.LastIndexOf('@');
        string host = userInfoEnd < 0 ? authority : authority[(userInfoEnd + 1)..];
        return ReferenceText.Shorten(scheme + Separator + host + path);
    }
}

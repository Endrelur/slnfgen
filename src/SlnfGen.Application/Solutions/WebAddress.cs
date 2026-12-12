using SlnfGen.Domain.Projects;

namespace SlnfGen.Application.Solutions;

/// <summary>
/// Shows the address of a web site entry without what may be secret. Parsers of addresses disagree on where the user info
/// ends, so the text is not parsed: an http or https address shows its scheme and the host that follows the last <c>@</c>, and
/// nothing before that <c>@</c> or after the host; any other address shows its scheme only.
/// </summary>
internal static class WebAddress
{
    private const string Separator = "://";
    private const int MaxSchemeLength = 16;
    private const string Unnamed = "an address";

    /// <summary>
    /// Gets what a finding shows of an address: <c>scheme://host</c> for http and https, the scheme for any other address.
    /// </summary>
    /// <param name="address">The address as the solution writes it.</param>
    /// <returns>The shown part, quoted when it holds a host.</returns>
    public static string Shown(string address)
    {
        string text = address.Trim();
        int colon = text.IndexOf(':', StringComparison.Ordinal);
        string scheme = colon < 0 ? string.Empty : text[..colon];
        if (!IsScheme(scheme))
        {
            return Unnamed;
        }

        bool web = scheme.Equals("http", StringComparison.OrdinalIgnoreCase) || scheme.Equals("https", StringComparison.OrdinalIgnoreCase);
        if (!web || !text[colon..].StartsWith(Separator, StringComparison.Ordinal))
        {
            return scheme;
        }

        string rest = text[(colon + Separator.Length)..];
        string afterUserInfo = rest[(rest.LastIndexOf('@') + 1)..];
        int end = afterUserInfo.IndexOfAny(['/', '?', '#']);
        string host = end < 0 ? afterUserInfo : afterUserInfo[..end];
        return "'" + ReferenceText.Shorten(scheme + Separator + host) + "'";
    }

    /// <summary>
    /// Tells whether a solution gives a name that a finding can show: a name that holds no address, since Visual Studio names
    /// a web site entry by its address.
    /// </summary>
    /// <param name="name">The name of the entry, or null.</param>
    /// <returns>True when the name can be shown.</returns>
    public static bool IsShownName(string? name)
    {
        return !string.IsNullOrWhiteSpace(name) && !name.Contains(':', StringComparison.Ordinal) && !name.Contains('@', StringComparison.Ordinal);
    }

    private static bool IsScheme(string scheme)
    {
        return scheme.Length is > 0 and <= MaxSchemeLength
            && char.IsAsciiLetter(scheme[0])
            && scheme.All(character => char.IsAsciiLetterOrDigit(character) || character is '+' or '-' or '.');
    }
}

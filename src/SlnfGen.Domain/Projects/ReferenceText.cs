namespace SlnfGen.Domain.Projects;

/// <summary>
/// Holds the limits on reference and path text: the longest expanded reference that is followed, and the longest text that a
/// message echoes. A reference past the first limit is reported as unresolved and not followed, so that a hostile project
/// cannot make a run allocate or print without bound.
/// </summary>
public static class ReferenceText
{
    /// <summary>
    /// The longest reference text, after property expansion, that is followed. A longer one is reported as unresolved.
    /// </summary>
    public const int MaxFollowedLength = 4096;

    /// <summary>
    /// The longest text that a message echoes from a path or a reference. Longer text is shortened with an ellipsis marker.
    /// </summary>
    public const int MaxEchoLength = 200;

    private const string EllipsisMarker = "...";

    /// <summary>
    /// Shortens text for a message, so that a message holds at most <see cref="MaxEchoLength"/> characters.
    /// </summary>
    /// <param name="text">The text to show.</param>
    /// <returns>The text itself when it is short enough, otherwise its start followed by the ellipsis marker.</returns>
    public static string Shorten(string text)
    {
        if (text.Length <= MaxEchoLength)
        {
            return text;
        }

        return text[..(MaxEchoLength - EllipsisMarker.Length)] + EllipsisMarker;
    }
}

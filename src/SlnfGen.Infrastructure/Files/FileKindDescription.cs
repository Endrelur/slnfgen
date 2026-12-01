namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Describes a kind of file in words for a message, so that every refusal of a non-regular file says the same thing.
/// </summary>
internal static class FileKindDescription
{
    /// <summary>
    /// Gets the words that name a kind of entry, such as "a named pipe", for use after "is" in a message.
    /// </summary>
    /// <param name="kind">The kind of entry at the path.</param>
    /// <returns>The description of the kind.</returns>
    public static string Of(FileKind kind)
    {
        return kind switch
        {
            FileKind.Directory => "a folder",
            FileKind.Device => "a device",
            FileKind.Pipe => "a named pipe",
            FileKind.Socket => "a socket",
            _ => "a special file",
        };
    }
}

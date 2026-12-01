namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// The kinds of entry that a path can name, as far as the input guard needs to tell them apart.
/// </summary>
internal enum FileKind
{
    /// <summary>
    /// An ordinary file that can be read to its end.
    /// </summary>
    Regular,

    /// <summary>
    /// A folder.
    /// </summary>
    Directory,

    /// <summary>
    /// A character or block device, such as /dev/zero. Reading it does not end.
    /// </summary>
    Device,

    /// <summary>
    /// A named pipe. Opening it waits for a writer.
    /// </summary>
    Pipe,

    /// <summary>
    /// A socket.
    /// </summary>
    Socket,

    /// <summary>
    /// Any other kind of entry.
    /// </summary>
    Other,
}

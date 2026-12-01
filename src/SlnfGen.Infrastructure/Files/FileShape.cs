namespace SlnfGen.Infrastructure.Files;

/// <summary>
/// Describes what a path names before it is opened: its kind, and its size when it is a regular file.
/// </summary>
/// <param name="Kind">The kind of entry at the path, with a symbolic link followed.</param>
/// <param name="Length">The size of the file in bytes. Zero for an entry that is not a regular file.</param>
internal sealed record FileShape(FileKind Kind, long Length);

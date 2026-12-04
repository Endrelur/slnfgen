namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// What a path below the NuGet package folder is, seen without following a symbolic link.
/// </summary>
internal enum PackageEntry
{
    /// <summary>
    /// Nothing is there, or it cannot be seen.
    /// </summary>
    Missing,

    /// <summary>
    /// A folder that is not a link.
    /// </summary>
    Directory,

    /// <summary>
    /// A file that is not a link. Whether it is a regular file is checked when it is read.
    /// </summary>
    File,

    /// <summary>
    /// A symbolic link or another reparse point, which is never followed.
    /// </summary>
    Link,
}

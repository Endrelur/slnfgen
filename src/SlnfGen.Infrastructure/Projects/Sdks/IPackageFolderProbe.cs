namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Looks at the paths below the NuGet package folder, one path at a time, so that the folder is never listed.
/// </summary>
internal interface IPackageFolderProbe
{
    /// <summary>
    /// Tells what a path is, without following a symbolic link at the path itself.
    /// </summary>
    /// <param name="fullPath">The full path.</param>
    /// <returns>What the path is.</returns>
    PackageEntry EntryOf(string fullPath);
}

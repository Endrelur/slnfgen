using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;

namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Looks at the paths below the NuGet package folder on the disk, one path at a time.
/// </summary>
internal sealed class PackageFolderProbe : IPackageFolderProbe
{
    private const int MissingAttributes = -1;

    /// <inheritdoc/>
    public string? NuGetPackagesVariable()
    {
        return Environment.GetEnvironmentVariable("NUGET_PACKAGES");
    }

    /// <inheritdoc/>
    public PackageEntry EntryOf(string fullPath)
    {
        BoundaryFailure failure = new(ErrorCode.ProjectUnreadable, fullPath, "Package folder entry");
        Result<PackageEntry> entry = BoundaryGuard.Run(failure, () => Describe(fullPath));
        return entry.TryGetValue(out PackageEntry kind) ? kind : PackageEntry.Missing;
    }

    private static PackageEntry Describe(string fullPath)
    {
        // FileInfo describes the path itself, not what a link at the path points at: its attributes are those of the link.
        var info = new FileInfo(fullPath);
        FileAttributes attributes = info.Attributes;
        if ((int)attributes == MissingAttributes)
        {
            return PackageEntry.Missing;
        }

        if (info.LinkTarget is not null || attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            return PackageEntry.Link;
        }

        return attributes.HasFlag(FileAttributes.Directory) ? PackageEntry.Directory : PackageEntry.File;
    }
}

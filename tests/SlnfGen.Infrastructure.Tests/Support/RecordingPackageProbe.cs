using SlnfGen.Infrastructure.Projects.Sdks;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// A probe of the NuGet package folder that records every path it is asked about, so that a test sees what a run looked at.
/// </summary>
internal sealed class RecordingPackageProbe : IPackageFolderProbe
{
    private readonly PackageFolderProbe disk = new();

    /// <summary>
    /// Gets the paths the run asked about, in order.
    /// </summary>
    public List<string> Paths { get; } = [];

    /// <inheritdoc/>
    public PackageEntry EntryOf(string fullPath)
    {
        lock (Paths)
        {
            Paths.Add(fullPath);
        }

        return disk.EntryOf(fullPath);
    }
}

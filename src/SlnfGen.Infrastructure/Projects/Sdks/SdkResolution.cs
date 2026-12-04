using SlnfGen.Domain.Projects;

namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// What an SDK import leads to: nothing new, because no file pins the SDK to a version; a finding, because the pinned SDK is not
/// read; or the SDK's Sdk.props and Sdk.targets in the package folder.
/// </summary>
/// <param name="Finding">The GEN009 finding when the SDK is pinned but not read, otherwise null.</param>
/// <param name="PropsPath">The full path of the SDK's Sdk.props when it is read and has one, otherwise null.</param>
/// <param name="TargetsPath">The full path of the SDK's Sdk.targets when it is read and has one, otherwise null.</param>
internal sealed record SdkResolution(UnresolvedReference? Finding, string? PropsPath, string? TargetsPath)
{
    /// <summary>
    /// Gets the outcome of an SDK that no file pins to a version, such as Microsoft.NET.Sdk: the import keeps its 0.2.0 meaning.
    /// </summary>
    public static SdkResolution Unpinned { get; } = new(Finding: null, PropsPath: null, TargetsPath: null);

    /// <summary>
    /// Makes the outcome of a pinned SDK that is not read.
    /// </summary>
    /// <param name="name">The SDK's name.</param>
    /// <param name="reason">The version and why it is not read.</param>
    /// <returns>The outcome.</returns>
    public static SdkResolution NotRead(string name, string reason)
    {
        UnresolvedReference finding = new(Include: NuGetNames.Shown(name), Reason: reason, Kind: UnresolvedReferenceKind.SdkNotRead);
        return new SdkResolution(finding, PropsPath: null, TargetsPath: null);
    }
}

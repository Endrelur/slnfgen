using SlnfGen.Infrastructure.Projects.Evaluation;
using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Decides, once per run for each SDK, version and package folder, what an SDK import leads to. The pins come from the global.json
/// that applies to the solution; the package folder comes from the configuration only.
/// </summary>
/// <param name="probe">The probe of the package folder.</param>
/// <param name="globalJson">Finds the global.json that applies to the solution, or null when there is none.</param>
internal sealed class SdkCatalog(IPackageFolderProbe probe, Func<string?> globalJson)
{
    private readonly Lazy<IReadOnlyDictionary<string, string>> pins =
        new(() => GlobalJsonPins.Read(globalJson()), LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly ConcurrentDictionary<(string Name, string Version, string Folder), SdkResolution> resolutions = new();

    /// <summary>
    /// Decides what an SDK import leads to.
    /// </summary>
    /// <param name="sdk">The SDK the import names.</param>
    /// <param name="packageFolder">The package folder of the msbuildSdks option, or null when the option is off.</param>
    /// <returns>The outcome. An SDK that no file pins to a version is unpinned.</returns>
    public SdkResolution Resolve(SdkReference sdk, string? packageFolder)
    {
        string? version = sdk.Version ?? (pins.Value.TryGetValue(sdk.Name, out string? pinned) ? pinned : null);
        if (version is null)
        {
            return SdkResolution.Unpinned;
        }

        (string Name, string Version, string Folder) key = (sdk.Name, version, packageFolder ?? string.Empty);
        if (resolutions.TryGetValue(key, out SdkResolution? known))
        {
            return known;
        }

        return resolutions.GetOrAdd(key, entry => new SdkPackageLocator(probe).Locate(
            entry.Name,
            entry.Version,
            entry.Folder.Length == 0 ? null : entry.Folder));
    }
}

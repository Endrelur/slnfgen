using System.ComponentModel;

namespace SlnfGen.Infrastructure.Configuration;

/// <summary>
/// Describes the msbuildSdks object of the configuration file, which turns on the reading of SDKs pinned in global.json.
/// </summary>
[Description("Read the SDKs that global.json msbuild-sdks (or a project's Sdk=\"Name/Version\") pins to a version, such as "
    + "Microsoft.DotNet.Arcade.Sdk, from the NuGet package folder. Off by default: such an SDK is then reported as GEN009.")]
internal sealed class ConfigMSBuildSdksDocument
{
    /// <summary>
    /// Gets whether the SDK files are read. Absent means false.
    /// </summary>
    [Description("true reads only sdk/Sdk.props and sdk/Sdk.targets of the exact pinned version, and the files they import, "
        + "from the package folder. Nothing is restored, downloaded or run. Default false.")]
    public bool? Read
    {
        get; init;
    }

    /// <summary>
    /// Gets the package folder. Absent means the NuGet default for the user.
    /// </summary>
    [Description("The NuGet global packages folder that holds <id>/<version>/sdk. Relative to this file; ~ is the user's home. "
        + "Default: the NuGet default, NUGET_PACKAGES when it is set, else ~/.nuget/packages.")]
    public string? PackageFolder
    {
        get; init;
    }
}

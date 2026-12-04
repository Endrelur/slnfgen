namespace SlnfGen.Contracts.Configuration;

/// <summary>
/// The msbuildSdks part of the configuration: whether the SDKs that global.json or a project pins to a version are read from the
/// NuGet package folder.
/// </summary>
/// <param name="Read">Whether the Sdk.props and Sdk.targets of such an SDK are read. False by default.</param>
/// <param name="PackageFolder">The package folder as the configuration writes it, or null for the NuGet default
/// (<c>NUGET_PACKAGES</c>, else <c>~/.nuget/packages</c>).</param>
public sealed record MSBuildSdksOption(bool Read, string? PackageFolder = null);

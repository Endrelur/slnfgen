namespace SlnfGen.Infrastructure.Projects.Sdks;

/// <summary>
/// Finds the Sdk.props and Sdk.targets of one SDK version in the NuGet package folder, at &lt;folder&gt;/&lt;id&gt;/&lt;version&gt;/Sdk.
/// Each path below the folder is looked at on its own, so the folder is never listed, and a link anywhere on the way is refused.
/// </summary>
/// <param name="probe">The probe of the package folder.</param>
internal sealed class SdkPackageLocator(IPackageFolderProbe probe)
{
    private const string NotPlain = "is not read: its name or version is not a plain NuGet package id or version";
    private const string Home = "~";
    private const string DefaultFolder = "~/.nuget/packages";
    private const string PropsFile = "Sdk.props";
    private const string TargetsFile = "Sdk.targets";
    private static readonly string[] SdkFolders = ["Sdk", "sdk"];

    /// <summary>
    /// Locates an SDK version.
    /// </summary>
    /// <param name="name">The SDK's name.</param>
    /// <param name="version">The exact version.</param>
    /// <param name="packageFolder">The package folder of the option, empty for the NuGet default, or null when the option is off.</param>
    /// <returns>The files, or the finding that says why they are not read. No message names a path.</returns>
    public SdkResolution Locate(string name, string version, string? packageFolder)
    {
        if (!NuGetNames.IsPlainId(name) || !NuGetNames.TryVersionFolder(version, out string? versionFolder))
        {
            return SdkResolution.NotRead(name, NotPlain);
        }

        if (packageFolder is null)
        {
            return SdkResolution.NotRead(name, $"{version} is not read: the msbuildSdks option is off");
        }

        string folder = Expanded(packageFolder.Length == 0 ? NuGetDefault() : packageFolder);
        if (!Path.IsPathFullyQualified(folder))
        {
            return SdkResolution.NotRead(name, $"{version} is not read: the package folder is not a full path");
        }

        PackageEntry root = probe.EntryOf(folder);
        if (root != PackageEntry.Directory)
        {
            return SdkResolution.NotRead(name, root == PackageEntry.Link
                ? $"{version} is not read: the package folder is a symbolic link, which is not followed"
                : $"{version} is not read: the package folder was not found");
        }

        return LocateIn(name, version, Path.Combine(folder, NuGetNames.FolderOfId(name), versionFolder), folder);
    }

    private string NuGetDefault()
    {
        string? variable = probe.NuGetPackagesVariable();
        return string.IsNullOrWhiteSpace(variable) ? DefaultFolder : variable.Trim();
    }

    private SdkResolution LocateIn(string name, string version, string versionPath, string folder)
    {
        PackageEntry idEntry = probe.EntryOf(Path.GetDirectoryName(versionPath)!);
        PackageEntry versionEntry = idEntry == PackageEntry.Directory ? probe.EntryOf(versionPath) : idEntry;
        if (versionEntry == PackageEntry.Link)
        {
            return Linked(name, version);
        }

        if (versionEntry != PackageEntry.Directory)
        {
            return SdkResolution.NotRead(name, $"{version} is not read: this version was not found in the package folder");
        }

        string? sdkPath = null;
        foreach (string candidate in SdkFolders)
        {
            string path = Path.Combine(versionPath, candidate);
            PackageEntry entry = probe.EntryOf(path);
            if (entry == PackageEntry.Link)
            {
                return Linked(name, version);
            }

            if (entry == PackageEntry.Directory)
            {
                sdkPath = path;
                break;
            }
        }

        if (sdkPath is null)
        {
            return SdkResolution.NotRead(name, $"{version} is not read: the package has no Sdk folder");
        }

        return FilesIn(name, version, sdkPath, folder);
    }

    private SdkResolution FilesIn(string name, string version, string sdkPath, string folder)
    {
        string props = Path.Combine(sdkPath, PropsFile);
        string targets = Path.Combine(sdkPath, TargetsFile);
        PackageEntry propsEntry = probe.EntryOf(props);
        PackageEntry targetsEntry = probe.EntryOf(targets);
        if (propsEntry == PackageEntry.Link || targetsEntry == PackageEntry.Link)
        {
            return Linked(name, version);
        }

        string? propsPath = propsEntry == PackageEntry.File ? props : null;
        string? targetsPath = targetsEntry == PackageEntry.File ? targets : null;
        if (propsPath is null && targetsPath is null)
        {
            return SdkResolution.NotRead(name, $"{version} is not read: the package has no Sdk.props or Sdk.targets");
        }

        // The id and the version are plain segments, so the files are below the folder; the check guards the rule, not the input.
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
        if (!Path.GetFullPath(sdkPath).StartsWith(root, StringComparison.Ordinal))
        {
            return SdkResolution.NotRead(name, NotPlain);
        }

        return new SdkResolution(Finding: null, PropsPath: propsPath, TargetsPath: targetsPath);
    }

    private static SdkResolution Linked(string name, string version)
    {
        return SdkResolution.NotRead(name, $"{version} is not read: a folder or file of the package is a symbolic link, which is not followed");
    }

    private static string Expanded(string folder)
    {
        bool fromHome = string.Equals(folder, Home, StringComparison.Ordinal)
            || folder.StartsWith(Home + "/", StringComparison.Ordinal)
            || folder.StartsWith(Home + "\\", StringComparison.Ordinal);
        if (!fromHome)
        {
            return folder;
        }

        // Each segment is joined on its own: Path.Combine keeps a '/' inside one argument as it is, which would leave the
        // default folder with mixed separators on Windows.
        string[] segments = folder[Home.Length..].Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        string path = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (string segment in segments)
        {
            path = Path.Combine(path, segment);
        }

        return path;
    }
}

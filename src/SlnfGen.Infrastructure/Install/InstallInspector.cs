using SlnfGen.Contracts.Install;
using SlnfGen.Domain.Releases;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Probes;
using System.Runtime.InteropServices;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Describes how the running slnfgen was installed. A copy is updatable only when it is the single-file release binary, which
/// runs as its own process and is not started through the dotnet host or from a build folder.
/// </summary>
internal sealed class InstallInspector(IPlatformFacts facts) : IInstallInspector
{
    private const string DotnetHostName = "dotnet";
    private const string DotnetHostWindowsName = "dotnet.exe";
    private const string ReleaseName = "slnfgen";
    private const string ReleaseWindowsName = "slnfgen.exe";
    private const string DefaultEntryName = "slnfgen.dll";
    private const string HowToFix = "Update it the way you installed it, or install the release binary.";

    /// <summary>
    /// Finds the running executable and checks that it is a self-contained release binary.
    /// </summary>
    /// <returns>The executable and its folder, or a failure that says how this copy was started.</returns>
    public Result<InstalledExecutable> LocateExecutable()
    {
        string? processPath = facts.ProcessPath;
        if (string.IsNullOrEmpty(processPath))
        {
            return NotSelfContained("slnfgen cannot find its own executable, so it cannot update itself.");
        }

        string fileName = Path.GetFileName(processPath);
        if (IsDotnetHost(fileName))
        {
            return NotSelfContained($"This copy was started with 'dotnet {EntryName()}'. {HowToFix}");
        }

        if (!IsReleaseName(fileName))
        {
            return NotSelfContained($"This copy is named '{fileName}', not slnfgen. {HowToFix}");
        }

        string? entryLocation = facts.EntryAssemblyLocation;
        if (!string.IsNullOrEmpty(entryLocation))
        {
            return NotSelfContained($"This copy runs from '{entryLocation}', which is not a single-file release binary. {HowToFix}");
        }

        string directory = Path.GetDirectoryName(processPath) ?? string.Empty;
        return Result.Success(new InstalledExecutable(processPath, directory));
    }

    /// <summary>
    /// Finds the release platform of this machine from its operating system and processor architecture.
    /// </summary>
    /// <returns>The platform, or an <see cref="ErrorCode.UpdateUnsupportedPlatform"/> failure.</returns>
    public Result<ReleasePlatform> CurrentPlatform()
    {
        return ReleasePlatform.Find($"{OperatingSystemName()}-{ArchitectureName(facts.ProcessArchitecture)}");
    }

    /// <summary>
    /// Checks that a new file can be created in the folder of the executable.
    /// </summary>
    /// <param name="directory">The folder of the executable.</param>
    /// <returns>Success, or a failure that names the folder and how to install in a writable one.</returns>
    public Result CheckWritable(string directory)
    {
        if (WritePermissionProbe.CanWriteTo(directory))
        {
            return Result.Success();
        }

        return Result.Failure(new Error(
            Code: ErrorCode.UpdateNotWritable,
            Message: $"The folder '{directory}' does not accept new files, so this copy cannot replace itself. "
                + "Install slnfgen into a folder you own, such as ~/.local/bin, with the install script. "
                + "That needs no sudo. Then run 'slnfgen update' again.",
            Path: directory));
    }

    private string EntryName()
    {
        return facts.CommandLineArgs.Count > 0 ? Path.GetFileName(facts.CommandLineArgs[0]) : DefaultEntryName;
    }

    private string OperatingSystemName()
    {
        if (facts.IsWindows)
        {
            return "win";
        }

        if (facts.IsMacOS)
        {
            return "osx";
        }

        return facts.IsLinux ? "linux" : "unknown";
    }

    private static string ArchitectureName(Architecture architecture)
    {
        return architecture switch
        {
            Architecture.X64 => "x64",
            Architecture.Arm64 => "arm64",
            Architecture.X86 => "x86",
            Architecture.Arm => "arm",
            _ => "other",
        };
    }

    private static bool IsDotnetHost(string fileName)
    {
        return string.Equals(fileName, DotnetHostName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, DotnetHostWindowsName, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsReleaseName(string fileName)
    {
        return string.Equals(fileName, ReleaseName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(fileName, ReleaseWindowsName, StringComparison.OrdinalIgnoreCase);
    }

    private static Result<InstalledExecutable> NotSelfContained(string message)
    {
        return Result.Failure<InstalledExecutable>(new Error(
            Code: ErrorCode.UpdateNotSelfContained,
            Message: message,
            Path: null));
    }
}

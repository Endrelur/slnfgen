using System.Reflection;
using System.Runtime.InteropServices;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Reads the platform and the running process from the operating system and the runtime.
/// </summary>
internal sealed class SystemPlatformFacts : IPlatformFacts
{
    /// <summary>
    /// Gets the full path of the running process.
    /// </summary>
    public string? ProcessPath => Environment.ProcessPath;

    /// <summary>
    /// Gets the location of the entry assembly, which is empty for a single-file bundle.
    /// </summary>
    public string? EntryAssemblyLocation => Assembly.GetEntryAssembly()?.Location;

    /// <summary>
    /// Gets the command line of the process.
    /// </summary>
    public IReadOnlyList<string> CommandLineArgs => Environment.GetCommandLineArgs();

    /// <summary>
    /// Gets a value that is true when the operating system is Linux.
    /// </summary>
    public bool IsLinux => OperatingSystem.IsLinux();

    /// <summary>
    /// Gets a value that is true when the operating system is Windows.
    /// </summary>
    public bool IsWindows => OperatingSystem.IsWindows();

    /// <summary>
    /// Gets a value that is true when the operating system is macOS.
    /// </summary>
    public bool IsMacOS => OperatingSystem.IsMacOS();

    /// <summary>
    /// Gets the processor architecture of the process.
    /// </summary>
    public Architecture ProcessArchitecture => RuntimeInformation.ProcessArchitecture;
}

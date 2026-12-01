using System.Runtime.InteropServices;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Describes the platform and the running process, so that the install checks do not read process-wide state directly and
/// can be tested as any kind of copy.
/// </summary>
internal interface IPlatformFacts
{
    /// <summary>
    /// Gets the full path of the running process, such as the executable of a single-file release.
    /// </summary>
    string? ProcessPath
    {
        get;
    }

    /// <summary>
    /// Gets the location of the entry assembly, which is empty for a single-file bundle.
    /// </summary>
    string? EntryAssemblyLocation
    {
        get;
    }

    /// <summary>
    /// Gets the command line of the process, whose first item is the program or the assembly that was started.
    /// </summary>
    IReadOnlyList<string> CommandLineArgs
    {
        get;
    }

    /// <summary>
    /// Gets a value that is true when the operating system is Linux.
    /// </summary>
    bool IsLinux
    {
        get;
    }

    /// <summary>
    /// Gets a value that is true when the operating system is Windows.
    /// </summary>
    bool IsWindows
    {
        get;
    }

    /// <summary>
    /// Gets a value that is true when the operating system is macOS.
    /// </summary>
    bool IsMacOS
    {
        get;
    }

    /// <summary>
    /// Gets the processor architecture of the process.
    /// </summary>
    Architecture ProcessArchitecture
    {
        get;
    }
}

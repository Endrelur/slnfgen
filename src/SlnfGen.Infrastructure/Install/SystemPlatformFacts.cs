using System.Runtime.InteropServices;

namespace SlnfGen.Infrastructure.Install;

/// <summary>
/// Reads the platform and the running process from the operating system and the runtime.
/// </summary>
internal sealed class SystemPlatformFacts : IPlatformFacts
{
    private const string AssemblyFileName = "slnfgen.dll";

    /// <summary>
    /// Gets the full path of the running process.
    /// </summary>
    public string? ProcessPath => Environment.ProcessPath;

    /// <summary>
    /// Gets the managed assembly that sits beside the process, which is the case for an apphost in a build output. A
    /// single-file release has none, so the result is null for it. Reading the assembly location is not used, because it
    /// is empty in a single-file app and the trimming analyzer reports it as an error.
    /// </summary>
    public string? AssemblyBesideProcess
    {
        get
        {
            string? processPath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(processPath))
            {
                return null;
            }

            string candidate = Path.Combine(Path.GetDirectoryName(processPath) ?? string.Empty, AssemblyFileName);
            return File.Exists(candidate) ? candidate : null;
        }
    }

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

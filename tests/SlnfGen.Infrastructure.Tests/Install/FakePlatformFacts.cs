using System.Runtime.InteropServices;
using SlnfGen.Infrastructure.Install;

namespace SlnfGen.Infrastructure.Tests.Install;

/// <summary>
/// Describes a platform and a process for the install tests, so that each test runs as a chosen kind of copy of slnfgen.
/// </summary>
internal sealed record FakePlatformFacts : IPlatformFacts
{
    /// <summary>
    /// Gets the path of the running process.
    /// </summary>
    public string? ProcessPath
    {
        get;
        init;
    }

    /// <summary>
    /// Gets the location of the entry assembly, which is empty for a single-file bundle.
    /// </summary>
    public string? AssemblyBesideProcess
    {
        get;
        init;
    }

    /// <summary>
    /// Gets the command line of the process.
    /// </summary>
    public IReadOnlyList<string> CommandLineArgs
    {
        get;
        init;
    } = ["/home/user/.local/bin/slnfgen"];

    /// <summary>
    /// Gets a value that is true when the operating system is Linux.
    /// </summary>
    public bool IsLinux
    {
        get;
        init;
    } = true;

    /// <summary>
    /// Gets a value that is true when the operating system is Windows.
    /// </summary>
    public bool IsWindows
    {
        get;
        init;
    }

    /// <summary>
    /// Gets a value that is true when the operating system is macOS.
    /// </summary>
    public bool IsMacOS
    {
        get;
        init;
    }

    /// <summary>
    /// Gets the processor architecture of the process.
    /// </summary>
    public Architecture ProcessArchitecture
    {
        get;
        init;
    } = Architecture.X64;
}

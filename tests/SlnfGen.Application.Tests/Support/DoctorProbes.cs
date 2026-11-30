using NSubstitute;
using SlnfGen.Contracts.Environment;
using SlnfGen.Contracts.FileSystem;

namespace SlnfGen.Application.Tests.Support;

/// <summary>
/// Holds the environment and file system substitutes that doctor tests share. A healthy machine is the default: the SDK
/// is present, the terminal is interactive, and every path exists and is writable.
/// </summary>
internal sealed class DoctorProbes
{
    /// <summary>
    /// Creates probes that describe a healthy machine.
    /// </summary>
    public DoctorProbes()
    {
        Environment.RuntimeDescription.Returns(".NET 10.0.0 runtime");
        Environment.IsDotnetSdkAvailable().Returns(returnThis: true);
        Environment.IsInteractiveTerminal.Returns(returnThis: true);
        FileSystem.FileExists(Arg.Any<string>()).Returns(returnThis: true);
        FileSystem.DirectoryExists(Arg.Any<string>()).Returns(returnThis: true);
        FileSystem.CanWriteToDirectory(Arg.Any<string>()).Returns(returnThis: true);
    }

    /// <summary>
    /// Gets the environment probe substitute.
    /// </summary>
    public IEnvironmentProbe Environment { get; } = Substitute.For<IEnvironmentProbe>();

    /// <summary>
    /// Gets the file system probe substitute.
    /// </summary>
    public IFileSystemProbe FileSystem { get; } = Substitute.For<IFileSystemProbe>();
}

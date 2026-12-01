using Shouldly;
using SlnfGen.Contracts.Install;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Install;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Runtime.InteropServices;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Install;

/// <summary>
/// Checks how the install is described: whether the running copy is a self-contained release binary, which platform it runs
/// on, and whether its folder accepts a new file.
/// </summary>
public sealed class InstallInspectorTests
{
    private const string DotnetHostMessage =
        "This copy was started with 'dotnet slnfgen.dll'. Update it the way you installed it, or install the release binary.";

    [Fact]
    public void LocateExecutable_StartedThroughTheDotnetHost_IsNotSelfContained_AndSaysHowItWasStarted()
    {
        var facts = new FakePlatformFacts
        {
            ProcessPath = "/usr/share/dotnet/dotnet",
            AssemblyBesideProcess = "/src/bin/Debug/net10.0/slnfgen.dll",
            CommandLineArgs = ["slnfgen.dll", "update"],
        };

        Error error = ResultAssertions.ErrorOf(new InstallInspector(facts).LocateExecutable());

        error.Code.ShouldBe(ErrorCode.UpdateNotSelfContained);
        error.Message.ShouldBe(DotnetHostMessage);
    }

    [Fact]
    public void LocateExecutable_FromABuildOutputApphost_IsNotSelfContained()
    {
        var facts = new FakePlatformFacts
        {
            ProcessPath = "/src/bin/Debug/net10.0/slnfgen",
            AssemblyBesideProcess = "/src/bin/Debug/net10.0/slnfgen.dll",
        };

        ResultAssertions.ErrorOf(new InstallInspector(facts).LocateExecutable()).Code
            .ShouldBe(ErrorCode.UpdateNotSelfContained);
    }

    [Fact]
    public void LocateExecutable_ForAnotherExecutableName_IsNotSelfContained()
    {
        var facts = new FakePlatformFacts { ProcessPath = "/home/user/bin/sln" };

        ResultAssertions.ErrorOf(new InstallInspector(facts).LocateExecutable()).Code
            .ShouldBe(ErrorCode.UpdateNotSelfContained);
    }

    [Fact]
    public void LocateExecutable_ForASingleFileRelease_ReturnsThePathAndTheFolder()
    {
        var facts = new FakePlatformFacts { ProcessPath = "/home/user/.local/bin/slnfgen", AssemblyBesideProcess = string.Empty };

        InstalledExecutable executable = ResultAssertions.ValueOf(new InstallInspector(facts).LocateExecutable());

        executable.Path.ShouldBeSamePathAs("/home/user/.local/bin/slnfgen");
        executable.Directory.ShouldBeSamePathAs("/home/user/.local/bin");
    }

    [Fact]
    public void LocateExecutable_ForTheWindowsName_IsAcceptedAsAReleaseBinary()
    {
        var facts = new FakePlatformFacts
        {
            ProcessPath = "/opt/slnfgen/slnfgen.exe",
            AssemblyBesideProcess = string.Empty,
            IsLinux = false,
            IsWindows = true,
        };

        ResultAssertions.ValueOf(new InstallInspector(facts).LocateExecutable()).Path.ShouldBeSamePathAs("/opt/slnfgen/slnfgen.exe");
    }

    [Theory]
    [InlineData(true, false, false, Architecture.X64, "linux-x64")]
    [InlineData(false, true, false, Architecture.X64, "win-x64")]
    [InlineData(false, false, true, Architecture.Arm64, "osx-arm64")]
    public void CurrentPlatform_OfASupportedPlatform_IsItsRuntimeIdentifier(
        bool linux,
        bool windows,
        bool macOs,
        Architecture architecture,
        string expected)
    {
        var facts = new FakePlatformFacts
        {
            IsLinux = linux,
            IsWindows = windows,
            IsMacOS = macOs,
            ProcessArchitecture = architecture,
        };

        ResultAssertions.ValueOf(new InstallInspector(facts).CurrentPlatform()).RuntimeIdentifier.ShouldBe(expected);
    }

    [Fact]
    public void CurrentPlatform_OfAnUnsupportedPlatform_IsUpdateUnsupportedPlatform()
    {
        var facts = new FakePlatformFacts { ProcessArchitecture = Architecture.Arm64 };

        Error error = ResultAssertions.ErrorOf(new InstallInspector(facts).CurrentPlatform());

        error.Code.ShouldBe(ErrorCode.UpdateUnsupportedPlatform);
        error.Message.ShouldContain("linux-arm64");
    }

    // An operating system that is neither Linux, Windows nor macOS must not be taken for Linux, even on x64.
    [Fact]
    public void CurrentPlatform_OfAnOperatingSystemThatIsNotLinuxWindowsOrMacOS_IsUnsupportedAndNotLinux()
    {
        var facts = new FakePlatformFacts { IsLinux = false, IsWindows = false, IsMacOS = false, ProcessArchitecture = Architecture.X64 };

        Error error = ResultAssertions.ErrorOf(new InstallInspector(facts).CurrentPlatform());

        error.Code.ShouldBe(ErrorCode.UpdateUnsupportedPlatform);
        error.Message.ShouldContain("unknown-x64");
    }

    [Fact]
    public void CurrentPlatform_OfAnUnknownArchitecture_IsUnsupported()
    {
        var facts = new FakePlatformFacts { IsLinux = true, ProcessArchitecture = Architecture.S390x };

        Error error = ResultAssertions.ErrorOf(new InstallInspector(facts).CurrentPlatform());

        error.Code.ShouldBe(ErrorCode.UpdateUnsupportedPlatform);
        error.Message.ShouldContain("linux-other");
    }

    [Fact]
    public void CheckWritable_InAnExistingFolder_Succeeds()
    {
        using var temp = new TempDirectory();

        new InstallInspector(new FakePlatformFacts()).CheckWritable(temp.FullPath).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CheckWritable_InAMissingFolder_IsNotWritableAndNamesTheFolder()
    {
        string missing = Path.Combine(Path.GetTempPath(), "slnfgen-missing-" + Guid.NewGuid().ToString("N"));

        Error error = ResultAssertions.ErrorOf(new InstallInspector(new FakePlatformFacts()).CheckWritable(missing));

        error.Code.ShouldBe(ErrorCode.UpdateNotWritable);
        error.Message.ShouldContain(missing);
        error.Message.ShouldContain("sudo");
    }
}

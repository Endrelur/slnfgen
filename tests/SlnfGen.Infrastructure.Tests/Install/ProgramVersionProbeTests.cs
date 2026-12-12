using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Install;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Runtime.Versioning;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Install;

/// <summary>
/// Runs real small programs through the version probe, so that the process start, the time limit, the output limit and the
/// closed input are checked against the operating system. The programs are POSIX shell scripts, so the tests run on Linux
/// and macOS only.
/// </summary>
public sealed class ProgramVersionProbeTests
{
    private static readonly ProbeLimits ShortLimits = new(Timeout: TimeSpan.FromSeconds(1), MaxOutputBytes: 4096);

    // The output limit is reached within milliseconds, but on a loaded machine the shell pipeline can take longer than the
    // one-second limit to start. The output-limit test is about the limit, not the time, so it gets a generous time limit.
    private static readonly ProbeLimits OutputLimits = new(Timeout: TimeSpan.FromSeconds(30), MaxOutputBytes: 4096);

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void PrintsTheVersion_ReturnsTheTrimmedText()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = WriteScript(temp, "echo 0.2.0");

        string output = ResultAssertions.ValueOf(new ProgramVersionProbe(ShortLimits).ReadVersionOutput(program));

        output.ShouldBe("0.2.0");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void ExitsWithAnError_IsAFailureThatNamesTheExitCode()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = WriteScript(temp, "echo 0.2.0\nexit 1");

        Error error = ResultAssertions.ErrorOf(new ProgramVersionProbe(ShortLimits).ReadVersionOutput(program));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("exited with code 1");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Hangs_IsStoppedAtTheTimeLimit()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = WriteScript(temp, "sleep 30");
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Error error = ResultAssertions.ErrorOf(new ProgramVersionProbe(ShortLimits).ReadVersionOutput(program));

        // The probe stops at its one-second limit, so the bound is about 17 times what the test takes on Linux, and still below
        // the 30 seconds that the program would sleep.
        clock.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20));
        error.Message.ShouldContain("did not finish before the time limit");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void PrintsMoreThanTheOutputLimit_IsAFailure()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = WriteScript(temp, "head -c 1048576 /dev/zero | tr '\\0' 'x'");

        Error error = ResultAssertions.ErrorOf(new ProgramVersionProbe(OutputLimits).ReadVersionOutput(program));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("more than 4096 bytes");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void ReadsNoInput_BecauseItsInputIsClosed()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = WriteScript(temp, "if read line; then echo \"input: $line\"; else echo \"no input\"; fi");

        string output = ResultAssertions.ValueOf(new ProgramVersionProbe(ShortLimits).ReadVersionOutput(program));

        output.ShouldBe("no input");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void NotExecutable_IsAFailureThatDoesNotStartTheProgram()
    {
        PlatformSkips.SkipOnWindows("The programs are POSIX shell scripts, which Windows does not run.");

        using var temp = new TempDirectory();
        string program = temp.WriteText("slnfgen", "#!/bin/sh\necho 0.2.0\n");

        Error error = ResultAssertions.ErrorOf(new ProgramVersionProbe(ShortLimits).ReadVersionOutput(program));

        error.Code.ShouldBe(ErrorCode.UpdateArchiveInvalid);
        error.Message.ShouldContain("could not be started");
    }

    private static string WriteScript(TempDirectory temp, string body)
    {
        string path = temp.WriteText("slnfgen", $"#!/bin/sh\n{body}\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return path;
    }
}

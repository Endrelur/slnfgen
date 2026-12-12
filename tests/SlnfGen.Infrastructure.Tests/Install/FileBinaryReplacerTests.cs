using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Install;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Runtime.Versioning;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Install;

/// <summary>
/// Checks the replacement of the installed executable. The POSIX path runs against real files in a temporary folder. The
/// Windows rename-aside path runs against an in-memory file system with a locked file, because Windows cannot be run here.
/// </summary>
public sealed class FileBinaryReplacerTests
{
    private const string Old = "old executable";
    private const string New = "new executable";

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public void Posix_ReplacesTheExecutableInOneRename_AndKeepsItExecutable()
    {
        // The POSIX modes exist only on Unix-like systems; the Windows steps are covered by the tests below.
        PlatformSkips.SkipOnWindows("The POSIX modes exist only on Unix-like systems; the Windows steps are covered by the tests below.");

        using var temp = new TempDirectory();
        string target = temp.WriteText("slnfgen", Old);
        string replacement = temp.WriteText("slnfgen.new.tmp", New);
        File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

        var replacer = new FileBinaryReplacer(new SystemReplacementFiles(), new FakePlatformFacts());
        Result result = replacer.Replace(target, replacement);

        result.IsSuccess.ShouldBeTrue();
        File.ReadAllText(target).ShouldBe(New);
        File.Exists(replacement).ShouldBeFalse();
        (File.GetUnixFileMode(target) & UnixFileMode.UserExecute).ShouldBe(UnixFileMode.UserExecute);
        Directory.GetFiles(temp.FullPath).Select(Path.GetFileName).Order(StringComparer.Ordinal).ShouldBe(["slnfgen"]);
    }

    [Fact]
    public void Posix_WhenTheReplacementIsInAnotherFolder_FailsAndKeepsTheOriginal()
    {
        using var temp = new TempDirectory();
        string target = temp.WriteText("install/slnfgen", Old);
        string replacement = temp.WriteText("elsewhere/slnfgen.new.tmp", New);

        Error error = ResultAssertions.ErrorOf(new FileBinaryReplacer(new SystemReplacementFiles(), new FakePlatformFacts())
            .Replace(target, replacement));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        File.ReadAllText(target).ShouldBe(Old);
        File.Exists(replacement).ShouldBeFalse();
    }

    [Fact]
    public void Posix_WhenTheReplacementIsMissing_FailsAndKeepsTheOriginal()
    {
        using var temp = new TempDirectory();
        string target = temp.WriteText("slnfgen", Old);

        ResultAssertions.ErrorOf(new FileBinaryReplacer(new SystemReplacementFiles(), new FakePlatformFacts())
            .Replace(target, Path.Combine(temp.FullPath, "missing.tmp"))).Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        File.ReadAllText(target).ShouldBe(Old);
    }

    [Fact]
    public void Posix_WhenTheMoveFails_KeepsTheOriginalAndRemovesTheReplacement()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/bin/slnfgen", Old);
        files.Put("/bin/slnfgen.new.tmp", New);
        files.LockForMove("/bin/slnfgen.new.tmp");

        Error error = ResultAssertions.ErrorOf(new FileBinaryReplacer(files, new FakePlatformFacts())
            .Replace("/bin/slnfgen", "/bin/slnfgen.new.tmp"));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        files.Get("/bin/slnfgen").ShouldBe(Old);
        files.Get("/bin/slnfgen.new.tmp").ShouldBeNull();
    }

    [Fact]
    public void Windows_ReplacesTheExecutableAndRemovesTheOldOne()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.new.tmp", New);

        ResultAssertions.ShouldSucceed(Replace(files, windows: true));

        files.Get("/opt/slnfgen.exe").ShouldBe(New);
        files.Get("/opt/slnfgen.exe.old").ShouldBeNull();
        files.Get("/opt/slnfgen.exe.new.tmp").ShouldBeNull();
        files.Moves.ShouldBe([
            ("/opt/slnfgen.exe", "/opt/slnfgen.exe.old"),
            ("/opt/slnfgen.exe.new.tmp", "/opt/slnfgen.exe"),
        ]);
    }

    [Fact]
    public void Windows_RemovesAStaleOldFileBeforeRenamingTheRunningFileAside()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.old", "stale");
        files.Put("/opt/slnfgen.exe.new.tmp", New);

        ResultAssertions.ShouldSucceed(Replace(files, windows: true));

        files.Operations.ShouldBe([
            "delete /opt/slnfgen.exe.old",
            "move /opt/slnfgen.exe -> /opt/slnfgen.exe.old",
            "move /opt/slnfgen.exe.new.tmp -> /opt/slnfgen.exe",
            "delete /opt/slnfgen.exe.old",
        ]);
        files.Get("/opt/slnfgen.exe").ShouldBe(New);
    }

    [Fact]
    public void Windows_WhenTheRunningFileIsLocked_FailsAndTheOriginalStays()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.new.tmp", New);
        files.LockForMove("/opt/slnfgen.exe");

        Error error = ResultAssertions.ErrorOf(Replace(files, windows: true));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        files.Get("/opt/slnfgen.exe").ShouldBe(Old);
        files.Get("/opt/slnfgen.exe.old").ShouldBeNull();
        files.Get("/opt/slnfgen.exe.new.tmp").ShouldBeNull();
    }

    [Fact]
    public void Windows_WhenTheNewFileCannotBeMovedIn_RestoresTheOriginal()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.new.tmp", New);
        files.LockForMove("/opt/slnfgen.exe.new.tmp");

        Error error = ResultAssertions.ErrorOf(Replace(files, windows: true));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        error.Message.ShouldNotContain("put back");
        files.Get("/opt/slnfgen.exe").ShouldBe(Old);
        files.Get("/opt/slnfgen.exe.old").ShouldBeNull();
        files.Get("/opt/slnfgen.exe.new.tmp").ShouldBeNull();
    }

    [Fact]
    public void Windows_WhenTheNewFileAndTheOriginalCannotBeMoved_SaysWhereTheOriginalIs()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.new.tmp", New);
        files.LockForMove("/opt/slnfgen.exe.new.tmp");
        files.LockForMove("/opt/slnfgen.exe.old");

        Error error = ResultAssertions.ErrorOf(Replace(files, windows: true));

        error.Code.ShouldBe(ErrorCode.UpdateReplaceFailed);
        error.Message.ShouldBe(
            "The new executable could not be moved in, and the original could not be put back. It is at '/opt/slnfgen.exe.old'.");
        error.Path.ShouldBe("/opt/slnfgen.exe");
        files.Get("/opt/slnfgen.exe.old").ShouldBe(Old);
        files.Get("/opt/slnfgen.exe").ShouldBeNull();
        files.Get("/opt/slnfgen.exe.new.tmp").ShouldBeNull();
    }

    [Fact]
    public void Windows_WhenTheOldFileCannotBeDeleted_StillSucceedsAndLeavesItForTheNextUpdate()
    {
        var files = new InMemoryReplacementFiles();
        files.Put("/opt/slnfgen.exe", Old);
        files.Put("/opt/slnfgen.exe.new.tmp", New);
        files.LockForDelete("/opt/slnfgen.exe.old");

        ResultAssertions.ShouldSucceed(Replace(files, windows: true));

        files.Get("/opt/slnfgen.exe").ShouldBe(New);
        files.Get("/opt/slnfgen.exe.old").ShouldBe(Old);
    }

    private static Result Replace(InMemoryReplacementFiles files, bool windows)
    {
        var platform = new FakePlatformFacts { IsLinux = !windows, IsWindows = windows };
        return new FileBinaryReplacer(files, platform).Replace(
            windows ? "/opt/slnfgen.exe" : "/opt/slnfgen",
            windows ? "/opt/slnfgen.exe.new.tmp" : "/opt/slnfgen.new.tmp");
    }
}

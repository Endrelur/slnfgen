using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// <summary>
/// Checks that the solution file and the project files are read only when they are regular files within their size limit.
/// A device, a named pipe or a folder is refused before it is opened, and a file above the limit is refused with an error
/// that names the path and the limit.
/// </summary>
/// </summary>
public sealed class RegularFileGuardSolutionTests : IDisposable
{
    private const long SolutionLimitBytes = 100L * 1024 * 1024;

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Read_SolutionSymlinkToDevice_FailsWithSolutionUnreadable()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string solutionPath = directory.PathOf("App.slnx");
        SpecialFiles.CreateSymlink(solutionPath, "/dev/zero");

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SolutionReader().Read(solutionPath)));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
    }

    [Fact]
    public void Read_SolutionNamedPipe_FailsWithSolutionUnreadable()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string solutionPath = directory.PathOf("App.slnx");
        SpecialFiles.CreateFifo(solutionPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SolutionReader().Read(solutionPath)));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
    }

    [Fact]
    public void Read_SolutionPathIsAFolder_FailsWithSolutionUnreadable()
    {
        string solutionPath = directory.PathOf("App.slnx");
        Directory.CreateDirectory(solutionPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SolutionReader().Read(solutionPath)));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("folder");
    }

    [Fact]
    public void Read_SolutionLargerThanTheLimit_FailsNamingThePathAndTheLimit()
    {
        string solutionPath = directory.PathOf("App.slnx");
        SpecialFiles.CreateSparseFile(solutionPath, SolutionLimitBytes + 1);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SolutionReader().Read(solutionPath)));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain(solutionPath);
        error.Message.ShouldContain("100 MB");
    }
}

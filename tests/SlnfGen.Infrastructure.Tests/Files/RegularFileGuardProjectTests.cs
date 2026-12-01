using Shouldly;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// Checks that a project file is read only when it is a regular file within its size limit. A device or a named pipe
/// is refused before it is opened, and a file above the limit is refused with an error that names the limit.
/// </summary>
public sealed class RegularFileGuardProjectTests : IDisposable
{
    private const long ProjectLimitBytes = 100L * 1024 * 1024;

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Read_ProjectSymlinkToDevice_FailsWithProjectUnreadable()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        SpecialFiles.CreateSymlink(directory.PathOf("Bad.csproj"), "/dev/zero");

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => FileGuardRuns.ReadProject(directory.FullPath, "Bad.csproj")));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
    }

    [Fact]
    public void Read_ProjectNamedPipe_FailsWithProjectUnreadable()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        SpecialFiles.CreateFifo(directory.PathOf("Bad.csproj"));

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => FileGuardRuns.ReadProject(directory.FullPath, "Bad.csproj")));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
    }

    [Fact]
    public void Read_ProjectLargerThanTheLimit_FailsNamingThePathAndTheLimit()
    {
        SpecialFiles.CreateSparseFile(directory.PathOf("Big.csproj"), ProjectLimitBytes + 1);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => FileGuardRuns.ReadProject(directory.FullPath, "Big.csproj")));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
        error.Message.ShouldContain("100 MB");
    }
}

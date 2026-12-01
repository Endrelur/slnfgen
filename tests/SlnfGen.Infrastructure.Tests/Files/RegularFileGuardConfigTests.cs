using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// <summary>
/// Checks that the configuration file and the filter files are read only when they are regular files within their size
/// limit. A device, a named pipe or a folder is refused before it is opened, and a file above the limit is refused with an
/// error that names the path and the limit.
/// </summary>
/// </summary>
public sealed class RegularFileGuardConfigTests : IDisposable
{
    private const long ConfigLimitBytes = 10L * 1024 * 1024;

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Load_ConfigSymlinkToDevice_FailsWithConfigInvalidWithoutReading()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string configPath = directory.PathOf("slnfgen.json");
        SpecialFiles.CreateSymlink(configPath, "/dev/zero");

        Result<SlnfGenConfig> result = FileGuardRuns.Completing(() => new JsonConfigLoader().Load(configPath));

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    [Fact]
    public void Load_ConfigNamedPipe_FailsWithConfigInvalidWithoutWaitingForAWriter()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string configPath = directory.PathOf("slnfgen.json");
        SpecialFiles.CreateFifo(configPath);

        Result<SlnfGenConfig> result = FileGuardRuns.Completing(() => new JsonConfigLoader().Load(configPath));

        ResultAssertions.ErrorOf(result).Code.ShouldBe(ErrorCode.ConfigInvalid);
    }

    [Fact]
    public void Load_ConfigPathIsAFolder_FailsWithConfigInvalidNamingTheFolder()
    {
        string configPath = directory.PathOf("slnfgen.json");
        Directory.CreateDirectory(configPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new JsonConfigLoader().Load(configPath)));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("folder");
        error.Message.ShouldContain(configPath);
    }

    [Fact]
    public void Load_ConfigLargerThanTheLimit_FailsNamingThePathAndTheLimit()
    {
        string configPath = directory.PathOf("slnfgen.json");
        SpecialFiles.CreateSparseFile(configPath, ConfigLimitBytes + 1);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new JsonConfigLoader().Load(configPath)));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain(configPath);
        error.Message.ShouldContain("10 MB");
    }

    [Fact]
    public void Read_FilterFileSymlinkToDevice_FailsWithOutputWriteFailed()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string slnfPath = directory.PathOf("backend.slnf");
        SpecialFiles.CreateSymlink(slnfPath, "/dev/zero");

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SlnfFileStore().Read(slnfPath)));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
    }

    [Fact]
    public void Read_FilterFileNamedPipe_FailsWithOutputWriteFailed()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string slnfPath = directory.PathOf("backend.slnf");
        SpecialFiles.CreateFifo(slnfPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SlnfFileStore().Read(slnfPath)));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
    }

    [Fact]
    public void Read_FilterFileLargerThanTheLimit_FailsNamingTheLimit()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        SpecialFiles.CreateSparseFile(slnfPath, ConfigLimitBytes + 1);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SlnfFileStore().Read(slnfPath)));

        error.Code.ShouldBe(ErrorCode.FilterUnreadable);
        error.Message.ShouldContain("10 MB");
    }
}

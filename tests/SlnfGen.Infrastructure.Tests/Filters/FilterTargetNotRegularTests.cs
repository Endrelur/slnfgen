using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.ErrorMapping;
using SlnfGen.Infrastructure.Files;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Filters;

/// <summary>
/// Checks that a filter path holding a device, a named pipe or a folder is never read as a filter and never replaced by
/// one. Both the read and the write fail with the output error, and the message names the path once.
/// </summary>
public sealed class FilterTargetNotRegularTests : IDisposable
{
    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Write_TargetIsANamedPipe_FailsWithOutputWriteFailedAndLeavesThePipe()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string slnfPath = directory.PathOf("backend.slnf");
        SpecialFiles.CreateFifo(slnfPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() =>
            new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [ProjectPath.From("App/App.csproj")]))));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Path.ShouldBeSamePathAs(slnfPath);
        FileShapeProbe.Describe(slnfPath, new BoundaryFailure(ErrorCode.OutputWriteFailed, slnfPath, "Filter file"))
            .TryGetValue(out FileShape? shape)
            .ShouldBeTrue();
        shape!.Kind.ShouldBe(FileKind.Pipe);
    }

    [Fact]
    public void Write_TargetIsAFolder_FailsWithOutputWriteFailedNamingThePathOnce()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        Directory.CreateDirectory(slnfPath);

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [])));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Message.Split(slnfPath).Length.ShouldBe(2);
        Directory.Exists(slnfPath).ShouldBeTrue();
    }

    [Fact]
    public void Read_TargetIsANamedPipe_FailsWithOutputWriteFailed()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string slnfPath = directory.PathOf("backend.slnf");
        SpecialFiles.CreateFifo(slnfPath);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.Completing(() => new SlnfFileStore().Read(slnfPath)));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Path.ShouldBeSamePathAs(slnfPath);
    }

    [Fact]
    public void Read_TargetIsAFolder_FailsWithOutputWriteFailedNamingThePathOnce()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        Directory.CreateDirectory(slnfPath);

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Read(slnfPath));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Message.Split(slnfPath).Length.ShouldBe(2);
    }
}

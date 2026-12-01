using Shouldly;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Filters;

/// <summary>
/// Checks that a failed write fails with the output error, names the target, and leaves no temporary file or
/// neighbouring file changed.
/// </summary>
public sealed class SlnfFileStoreWriteFailureTests : IDisposable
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
    public void Write_TargetIsADirectory_FailsWithOutputWriteFailedAndLeavesNoTemporaryFile()
    {
        string slnfPath = directory.PathOf("filters/backend.slnf");
        Directory.CreateDirectory(slnfPath);

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [])));

        error.Code.ShouldBe(ErrorCode.OutputWriteFailed);
        error.Path.ShouldBeSamePathAs(slnfPath);
        Directory.GetFiles(directory.PathOf("filters")).ShouldBeEmpty();
        Directory.Exists(slnfPath).ShouldBeTrue();
    }

    [Fact]
    public void Write_TargetIsADirectory_KeepsTheExistingContentOfOtherFiles()
    {
        string existingPath = directory.WriteText("filters/keep.slnf", "{ \"keep\": true }");
        string slnfPath = directory.PathOf("filters/backend.slnf");
        Directory.CreateDirectory(slnfPath);

        ResultAssertions.ErrorOf(new SlnfFileStore().Write(slnfPath, SolutionFilter.Create("App.slnx", [ProjectPath.From("A/A.csproj")])));

        File.ReadAllText(existingPath).ShouldBe("{ \"keep\": true }");
    }
}

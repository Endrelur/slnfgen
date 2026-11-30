using Shouldly;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Filters;

/// <summary>
/// Checks that writing a filter that is already on disk skips the write, and that a changed filter replaces the file.
/// </summary>
public sealed class SlnfFileStoreRewriteTests : IDisposable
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
    public void Write_UnchangedContent_ReturnsUnchangedAndKeepsTheFileTimestamp()
    {
        string slnfPath = directory.PathOf("backend.slnf");
        SlnfFileStore store = new();
        var filter = SolutionFilter.Create("App.slnx", [ProjectPath.From("A/A.csproj")]);
        ResultAssertions.ValueOf(store.Write(slnfPath, filter));
        DateTime oldTimestamp = new(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(slnfPath, oldTimestamp);

        WriteOutcome outcome = ResultAssertions.ValueOf(store.Write(slnfPath, filter));

        outcome.ShouldBe(WriteOutcome.Unchanged);
        File.GetLastWriteTimeUtc(slnfPath).ShouldBe(oldTimestamp);
    }

    [Fact]
    public void Write_ChangedContent_ReturnsWrittenAndReplacesTheFile()
    {
        string slnfPath = directory.WriteText("backend.slnf", "{ \"old\": true }");
        var filter = SolutionFilter.Create("App.slnx", [ProjectPath.From("A/A.csproj")]);

        WriteOutcome outcome = ResultAssertions.ValueOf(new SlnfFileStore().Write(slnfPath, filter));

        outcome.ShouldBe(WriteOutcome.Written);
        File.ReadAllText(slnfPath).ShouldContain("A\\\\A.csproj");
    }
}

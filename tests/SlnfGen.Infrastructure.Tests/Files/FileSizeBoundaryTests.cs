using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Configuration;
using SlnfGen.Infrastructure.Files;
using SlnfGen.Infrastructure.Filters;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Text;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Files;

/// <summary>
/// Checks the size limit of each kind of input at its exact value: a valid file of exactly the limit is accepted, and a
/// file one byte larger is refused with the size error. The files are valid and padded with whitespace, so that a
/// refusal can only come from the size.
/// </summary>
public sealed class FileSizeBoundaryTests : IDisposable
{
    private const string ConfigJson = "{ \"solution\": \"App.sln\", \"filters\": [ { \"name\": \"backend\" } ] }";
    private const string FilterJson = "{ \"solution\": { \"path\": \"App.slnx\", \"projects\": [] } }";
    private const string ProjectXml = "<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup><ProjectReference Include=\"..\\Lib\\Lib.csproj\" /></ItemGroup></Project>";
    private const string SolutionXml = "<Solution><Project Path=\"App/App.csproj\" /></Solution>";

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Load_ConfigExactlyAtTheLimit_Loads()
    {
        string configPath = WritePadded("slnfgen.json", ConfigJson, FileSizeLimits.ConfigAndFilterBytes);

        SlnfGenConfig config = ResultAssertions.ValueOf(new JsonConfigLoader().Load(configPath));

        config.Filters.Count.ShouldBe(1);
    }

    [Fact]
    public void Load_ConfigOneByteOverTheLimit_FailsWithTheSizeError()
    {
        string configPath = WritePadded("slnfgen.json", ConfigJson, FileSizeLimits.ConfigAndFilterBytes + 1);

        Error error = ResultAssertions.ErrorOf(new JsonConfigLoader().Load(configPath));

        error.Code.ShouldBe(ErrorCode.ConfigInvalid);
        error.Message.ShouldContain("10 MB");
    }

    [Fact]
    public void Read_FilterFileExactlyAtTheLimit_Reads()
    {
        string slnfPath = WritePadded("backend.slnf", FilterJson, FileSizeLimits.ConfigAndFilterBytes);

        ResultAssertions.ValueOf(new SlnfFileStore().Read(slnfPath));
    }

    [Fact]
    public void Read_FilterFileOneByteOverTheLimit_FailsWithTheSizeError()
    {
        string slnfPath = WritePadded("backend.slnf", FilterJson, FileSizeLimits.ConfigAndFilterBytes + 1);

        Error error = ResultAssertions.ErrorOf(new SlnfFileStore().Read(slnfPath));

        error.Code.ShouldBe(ErrorCode.FilterUnreadable);
        error.Message.ShouldContain("10 MB");
    }

    [Fact]
    public void Read_ProjectFileExactlyAtTheLimit_Reads()
    {
        WritePadded("App.csproj", ProjectXml, FileSizeLimits.SolutionAndProjectBytes);

        ProjectReferences references = ResultAssertions.ValueOf(FileGuardRuns.ReadProject(directory.FullPath, "App.csproj"));

        references.Resolved.ShouldBe([ProjectPath.From("../Lib/Lib.csproj")]);
    }

    [Fact]
    public void Read_ProjectFileOneByteOverTheLimit_FailsWithTheSizeError()
    {
        WritePadded("App.csproj", ProjectXml, FileSizeLimits.SolutionAndProjectBytes + 1);

        Error error = ResultAssertions.ErrorOf(FileGuardRuns.ReadProject(directory.FullPath, "App.csproj"));

        error.Code.ShouldBe(ErrorCode.ProjectUnreadable);
        error.Message.ShouldContain("100 MB");
    }

    [Fact]
    public void Read_SolutionFileExactlyAtTheLimit_Reads()
    {
        string solutionPath = WritePadded("App.slnx", SolutionXml, FileSizeLimits.SolutionAndProjectBytes);

        ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));
    }

    [Fact]
    public void Read_SolutionFileOneByteOverTheLimit_FailsWithTheSizeError()
    {
        string solutionPath = WritePadded("App.slnx", SolutionXml, FileSizeLimits.SolutionAndProjectBytes + 1);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("100 MB");
    }

    /// <summary>
    /// Writes a file of an exact length: the content, then spaces up to the length. Spaces are whitespace in JSON and XML
    /// after the value, so the content stays valid at every length.
    /// </summary>
    private string WritePadded(string relativePath, string content, long totalBytes)
    {
        string path = directory.PathOf(relativePath);
        byte[] head = Encoding.UTF8.GetBytes(content);
        byte[] spaces = new byte[64 * 1024];
        Array.Fill(spaces, (byte)' ');
        using FileStream stream = new(path, FileMode.CreateNew, FileAccess.Write);
        stream.Write(head);
        long remaining = totalBytes - head.Length;
        while (remaining > 0)
        {
            int chunk = (int)Math.Min(spaces.Length, remaining);
            stream.Write(spaces, 0, chunk);
            remaining -= chunk;
        }

        return path;
    }
}

using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks how the walk over literal imports of a Directory.Build file ends: a file that its own chain repeats is a cycle, and
/// a chain deeper than 16 levels or a project that reaches more than 64 files stops with one warning.
/// </summary>
public sealed class ImportWalkLimitTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const int DepthLimit = 16;
    private const int CountLimit = 64;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_ImportCycle_StopsAtTheRepeatAndWarnsOnce()
    {
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import("Loop.targets")));
        solution.WriteText("App/Loop.targets", ProjectXml.PlainDocument(ProjectXml.Import("Directory.Build.targets")));
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        ImportFindings.Cycles(references).Count.ShouldBe(1);
        ImportFindings.Unfollowed(references).ShouldBeEmpty();
    }

    [Fact]
    public void Read_ImportedFileAlsoImportedByAnotherFile_IsNotACycle()
    {
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Left.targets"),
            ProjectXml.Import("Right.targets")));
        solution.WriteText("App/Left.targets", ProjectXml.PlainDocument(ProjectXml.Import("Shared.targets")));
        solution.WriteText("App/Right.targets", ProjectXml.PlainDocument(ProjectXml.Import("Shared.targets")));
        solution.WriteText("App/Shared.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib\\Lib.csproj")));
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        ImportFindings.Cycles(references).ShouldBeEmpty();
        ImportFindings.Unfollowed(references).Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(DepthLimit, 0)]
    [InlineData(DepthLimit + 1, 1)]
    public void Read_ImportChainAtTheDepthLimit_ReadsSixteenLevelsAndWarnsBeyond(int fileCount, int expectedWarnings)
    {
        WriteChain(fileCount);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        ImportFindings.Limits(references).Count.ShouldBe(expectedWarnings);
        ImportFindings.Unfollowed(references).Count.ShouldBe(Math.Min(fileCount, DepthLimit));
    }

    [Theory]
    [InlineData(CountLimit - 1, 0)]
    [InlineData(CountLimit, 1)]
    public void Read_ProjectReachingTooManyFiles_StopsWithOneWarning(int importCount, int expectedWarnings)
    {
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            Enumerable.Range(1, importCount).Select(index => ProjectXml.Import($"Many\\File{index:D2}.targets")).ToArray()));
        for (int index = 1; index <= importCount; index++)
        {
            solution.WriteText($"App/Many/File{index:D2}.targets", ProjectXml.PlainDocument());
        }

        WriteSdkProject();

        ImportFindings.Limits(ReadSdkProject()).Count.ShouldBe(expectedWarnings);
    }

    [Fact]
    public void Read_SixtyFifthFileHoldsAReference_IsNotRead()
    {
        // The root file and 63 imports are the 64 files that the walk reads. The 64th import is the 65th distinct file: it is
        // reported as beyond the limit and must not be read, so its reference is never reported.
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            Enumerable.Range(1, CountLimit).Select(index => ProjectXml.Import($"Many\\File{index:D2}.targets")).ToArray()));
        for (int index = 1; index < CountLimit; index++)
        {
            solution.WriteText($"App/Many/File{index:D2}.targets", ProjectXml.PlainDocument());
        }

        solution.WriteText($"App/Many/File{CountLimit:D2}.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib\\Lib.csproj")));
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        ImportFindings.Limits(references).Count.ShouldBe(1);
        ImportFindings.Unfollowed(references).ShouldBeEmpty();
        ImportFindings.Unreadable(references).ShouldBeEmpty();
    }

    [Fact]
    public void Read_TwoBranchesBeyondTheDepthLimit_WarnOnlyOnce()
    {
        const int branchDepth = 20;
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Left01.targets"),
            ProjectXml.Import("Right01.targets")));
        foreach (string side in new[] { "Left", "Right" })
        {
            for (int level = 1; level <= branchDepth; level++)
            {
                var elements = new List<string> { ProjectXml.Reference("Lib.csproj") };
                if (level < branchDepth)
                {
                    elements.Add(ProjectXml.Import($"{side}{level + 1:D2}.targets"));
                }

                solution.WriteText($"App/{side}{level:D2}.targets", ProjectXml.PlainDocument([.. elements]));
            }
        }

        WriteSdkProject();

        ImportFindings.Limits(ReadSdkProject()).Count.ShouldBe(1);
    }

    /// <summary>
    /// Writes a chain of files, each importing the next by a literal path. The first file is the project's nearest
    /// Directory.Build.targets, so it is at depth one, and each file that imports another is one level deeper.
    /// </summary>
    /// <param name="fileCount">The number of files in the chain.</param>
    private void WriteChain(int fileCount)
    {
        for (int level = 1; level <= fileCount; level++)
        {
            string path = level == 1 ? "App/Directory.Build.targets" : $"App/Link{level:D2}.targets";
            var elements = new List<string> { ProjectXml.Reference($"Lib{level:D2}\\Lib{level:D2}.csproj") };
            if (level < fileCount)
            {
                elements.Add(ProjectXml.Import($"Link{level + 1:D2}.targets"));
            }

            solution.WriteText(path, ProjectXml.PlainDocument([.. elements]));
        }
    }

    private void WriteSdkProject()
    {
        solution.WriteText(SdkProject, ProjectXml.Document());
    }

    private ProjectReferences ReadSdkProject()
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject));
    }
}

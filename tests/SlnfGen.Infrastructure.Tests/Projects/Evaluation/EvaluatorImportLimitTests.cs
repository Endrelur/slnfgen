using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the limits of the evaluator, which the default reader uses: the depth of 16 levels, which stops every branch and
/// warns once, and the 64 files of one project, which stop the walk at the 64th file. The limits are checked on the edges and
/// on the warnings, so a change of either limit by one shows.
/// </summary>
public sealed class EvaluatorImportLimitTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const int DepthLimit = 16;
    private const int CountLimit = 64;
    private const int BranchDepth = 20;
    private const int ImportsPerFile = 1000;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData(DepthLimit, 0)]
    [InlineData(DepthLimit + 1, 1)]
    public void Read_ChainAtTheDepthLimit_FollowsSixteenLevelsAndWarnsBeyond(int fileCount, int expectedWarnings)
    {
        WriteChain("Link", fileCount);
        WriteLibraries(fileCount);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        Limits(references).Count.ShouldBe(expectedWarnings);
        Edges(references).Count.ShouldBe(Math.Min(fileCount, DepthLimit));
    }

    [Fact]
    public void Read_TwoBranchesBeyondTheDepthLimit_WarnOnlyOnce()
    {
        WriteChain("Left", BranchDepth);
        WriteChain("Right", BranchDepth);
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Left01.targets"),
            ProjectXml.Import("Right01.targets")));
        WriteLibraries(BranchDepth, prefixes: ["Left", "Right"]);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        // The branches start at level two, because the Directory.Build.targets that imports them is level one.
        Limits(references).Count.ShouldBe(1);
        Edges(references).Count.ShouldBe(2 * (DepthLimit - 1));
    }

    [Theory]
    [InlineData(CountLimit - 1, 0)]
    [InlineData(CountLimit, 1)]
    public void Read_ProjectWithFilesBeyondTheCountLimit_StopsAtTheLimitAndWarnsOnce(int importCount, int expectedWarnings)
    {
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            Enumerable.Range(1, importCount).Select(index => ProjectXml.Import($"Many\\File{index:D2}.targets")).ToArray()));
        for (int index = 1; index <= importCount; index++)
        {
            solution.WriteText($"App/Many/File{index:D2}.targets", ProjectXml.PlainDocument(ProjectXml.Reference($"..\\..\\Lib{index:D2}\\Lib{index:D2}.csproj")));
        }

        WriteLibraries(importCount);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        Limits(references).Count.ShouldBe(expectedWarnings);
        Edges(references).Count.ShouldBe(Math.Min(importCount, CountLimit - 1));
    }

    [Fact]
    public void Read_SixtyFifthFileIsMalformed_IsNotParsed()
    {
        // The 65th distinct file is beyond the limit, so the evaluator neither parses it nor reports it as unreadable.
        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            Enumerable.Range(1, CountLimit).Select(index => ProjectXml.Import($"Many\\File{index:D2}.targets")).ToArray()));
        for (int index = 1; index < CountLimit; index++)
        {
            solution.WriteText($"App/Many/File{index:D2}.targets", ProjectXml.PlainDocument(ProjectXml.Reference($"..\\..\\Lib{index:D2}\\Lib{index:D2}.csproj")));
        }

        solution.WriteText($"App/Many/File{CountLimit:D2}.targets", "<Project><ItemGroup></Project>");
        WriteLibraries(CountLimit - 1);
        WriteSdkProject();

        ProjectReferences references = ReadSdkProject();

        Limits(references).Count.ShouldBe(1);
        Unreadable(references).ShouldBeEmpty();
        Edges(references).Count.ShouldBe(CountLimit - 1);
    }

    [Theory]
    [InlineData(ImportsPerFile, 0)]
    [InlineData(ImportsPerFile + 1, 1)]
    public void Read_ProjectFileWithImportElementsAroundTheBound_WarnsOnlyAboveIt(int importCount, int expectedWarnings)
    {
        // The project file's own Import elements are bounded like those of an imported file, and the warning names the project.
        string imports = string.Concat(Enumerable.Range(0, importCount).Select(_ => "  <Import Project=\"Never.targets\" Condition=\"false\" />\n"));
        solution.WriteText(SdkProject, "<Project Sdk=\"Microsoft.NET.Sdk\">\n" + imports + "  <ItemGroup>\n    <ProjectReference Include=\"..\\Lib\\Lib.csproj\" />\n  </ItemGroup>\n</Project>\n");
        solution.WriteText("Lib/Lib.csproj", ProjectXml.Document());

        ProjectReferences references = ReadSdkProject();

        Limits(references).Count.ShouldBe(expectedWarnings);
        Edges(references).ShouldBe(["Lib/Lib.csproj"]);
    }

    /// <summary>
    /// Writes a chain of files, each importing the next by a literal path. The first file is the Directory.Build.targets of the
    /// project, so it is at level one, and each file is one level deeper. Each file holds one ProjectReference to a library
    /// named after its level and the prefix.
    /// </summary>
    /// <param name="prefix">The name prefix of the chain's files.</param>
    /// <param name="fileCount">The number of files in the chain.</param>
    private void WriteChain(string prefix, int fileCount)
    {
        for (int level = 1; level <= fileCount; level++)
        {
            string path = level == 1 && string.Equals(prefix, "Link", StringComparison.Ordinal) ? "App/Directory.Build.targets" : $"App/{prefix}{level:D2}.targets";
            var elements = new List<string> { ProjectXml.Reference($"..\\{prefix}{level:D2}\\{prefix}{level:D2}.csproj") };
            if (level < fileCount)
            {
                elements.Add(ProjectXml.Import($"{prefix}{level + 1:D2}.targets"));
            }

            solution.WriteText(path, ProjectXml.PlainDocument([.. elements]));
        }
    }

    private void WriteLibraries(int count, string[]? prefixes = null)
    {
        foreach (string prefix in prefixes ?? ["Lib"])
        {
            for (int index = 1; index <= count; index++)
            {
                string name = prefixes is null ? $"Lib{index:D2}" : $"{prefix}{index:D2}";
                solution.WriteText($"{name}/{name}.csproj", ProjectXml.Document());
            }
        }
    }

    private void WriteSdkProject()
    {
        solution.WriteText(SdkProject, ProjectXml.Document());
    }

    private ProjectReferences ReadSdkProject()
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: true));
    }

    private static List<string> Edges(ProjectReferences references)
    {
        return references.Resolved.Select(path => path.Value).ToList();
    }

    private static List<UnresolvedReference> Limits(ProjectReferences references)
    {
        return references.Unresolved.Where(reference => reference.Kind == UnresolvedReferenceKind.ImportLimit).ToList();
    }

    private static List<UnresolvedReference> Unreadable(ProjectReferences references)
    {
        return references.Unresolved.Where(reference => reference.Kind == UnresolvedReferenceKind.ImportUnreadable).ToList();
    }
}

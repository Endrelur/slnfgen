using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the cost of imports that carry ProjectReferences: a fan of many imported files, a diamond of imports and a sequence
/// of imports that are found one at a time. The number of evaluation passes is counted, so a restart per file or per path
/// through a diamond shows as a number, not only as time.
/// </summary>
public sealed class ImportFanTests : IDisposable
{
    private const int FinishBoundSeconds = 3;

    // The Directory.Build.props counts as one of the 64 files that one project follows.
    private const int FilesBesideTheChainRoot = 63;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData(40)]
    [InlineData(200)]
    public async Task Read_FanOfImportsThatEachCarryAReference_FollowsEveryReferenceInOnePassPerProject(int importCount)
    {
        string imports = string.Concat(Enumerable.Range(0, importCount).Select(index => ProjectXml.Import($"g{index}.props")));
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(imports));
        List<string> expected = [];
        for (int index = 0; index < importCount; index++)
        {
            solution.WriteText($"g{index}.props", EvaluatedReads.PlainFile(Reference($"src\\C{index}\\C{index}.csproj")));
            solution.WriteText($"src/C{index}/C{index}.csproj", ProjectXml.Document());
            if (index < FilesBesideTheChainRoot)
            {
                expected.Add($"src/C{index}/C{index}.csproj");
            }
        }

        solution.WriteText("src/A/A.csproj", ProjectXml.Document());
        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);
        ProjectReferences? first = null;

        bool finished = await WithinBound.FinishesAsync(
            () =>
            {
                first = Read(reader, "src/A/A.csproj");
                for (int index = 0; index < importCount; index++)
                {
                    Read(reader, $"src/C{index}/C{index}.csproj");
                }
            },
            FinishBoundSeconds);

        finished.ShouldBeTrue($"the reads did not finish within {FinishBoundSeconds} seconds");
        EvaluatedReads.Edges(first!).ShouldBe(expected);
        EvaluatedReads.Findings(first!, UnresolvedReferenceKind.ImportLimit).Count.ShouldBe(importCount > FilesBesideTheChainRoot ? 1 : 0);
        run.PassCount.ShouldBe(importCount + 1);
    }

    [Fact]
    public void Read_DiamondOfStaticImports_FollowsEachReferenceOnceInOnePass()
    {
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            ProjectXml.Import("left.props") + ProjectXml.Import("right.props")));
        solution.WriteText("left.props", EvaluatedReads.PlainFile(ProjectXml.Import("base.props") + Reference("Left\\Left.csproj")));
        solution.WriteText("right.props", EvaluatedReads.PlainFile(ProjectXml.Import("base.props") + Reference("Right\\Right.csproj")));
        solution.WriteText("base.props", EvaluatedReads.PlainFile(Reference("Base\\Base.csproj")));
        WriteProjects("Left", "Right", "Base", "App");
        var run = new EvaluationRun();

        ProjectReferences references = Read(new ProjectReferenceReader(new ImportIndex(), run, followImports: true), "App/App.csproj");

        EvaluatedReads.Edges(references).ShouldBe(["Base/Base.csproj", "Left/Left.csproj", "Right/Right.csproj"], ignoreOrder: true);
        run.PassCount.ShouldBe(1);
    }

    [Fact]
    public void Read_DiamondOfImportsThroughAProperty_RestartsOnceForTheSharedFile()
    {
        // The shared file is named by a property, so the chain does not hold it and the first pass reaches it from both sides.
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            "<PropertyGroup><Shared>$(MSBuildThisFileDirectory)base.props</Shared></PropertyGroup>"
            + ProjectXml.Import("left.props") + ProjectXml.Import("right.props")));
        solution.WriteText("left.props", EvaluatedReads.PlainFile(ProjectXml.Import("$(Shared)") + Reference("Left\\Left.csproj")));
        solution.WriteText("right.props", EvaluatedReads.PlainFile(ProjectXml.Import("$(Shared)") + Reference("Right\\Right.csproj")));
        solution.WriteText("base.props", EvaluatedReads.PlainFile(Reference("Base\\Base.csproj")));
        WriteProjects("Left", "Right", "Base", "App");
        var run = new EvaluationRun();

        ProjectReferences references = Read(new ProjectReferenceReader(new ImportIndex(), run, followImports: true), "App/App.csproj");

        EvaluatedReads.Edges(references).ShouldBe(["Base/Base.csproj", "Left/Left.csproj", "Right/Right.csproj"], ignoreOrder: true);
        run.PassCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(30, 31, 30)]
    [InlineData(70, 64, 63)]
    public async Task Read_ImportsFoundOneAtATime_RestartOncePerFileWithinTheBound(int fileCount, int passes, int edges)
    {
        // Each file names the next one in a property, so each pass finds one more file: the worst case of the restarts. The
        // limit of 64 files per project ends the sequence, so the passes stay within it.
        string imports = string.Concat(Enumerable.Range(1, fileCount).Select(index => ProjectXml.Import($"$(Next{index})")));
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            "<PropertyGroup><Next1>$(MSBuildThisFileDirectory)f1.props</Next1></PropertyGroup>" + imports));
        List<string> expected = [];
        for (int index = 1; index <= fileCount; index++)
        {
            string next = $"<PropertyGroup><Next{index + 1}>$(MSBuildThisFileDirectory)f{index + 1}.props</Next{index + 1}></PropertyGroup>";
            solution.WriteText($"f{index}.props", EvaluatedReads.PlainFile(next + Reference($"L{index}\\L{index}.csproj")));
            solution.WriteText($"L{index}/L{index}.csproj", ProjectXml.Document());
            expected.Add($"L{index}/L{index}.csproj");
        }

        solution.WriteText("App/App.csproj", ProjectXml.Document());
        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);
        ProjectReferences? references = null;

        bool finished = await WithinBound.FinishesAsync(() => references = Read(reader, "App/App.csproj"), FinishBoundSeconds);

        finished.ShouldBeTrue($"the read did not finish within {FinishBoundSeconds} seconds");
        EvaluatedReads.Edges(references!).ShouldBe(expected.Take(edges));
        run.PassCount.ShouldBe(passes);
    }

    private void WriteProjects(params string[] names)
    {
        foreach (string name in names)
        {
            solution.WriteText($"{name}/{name}.csproj", ProjectXml.Document());
        }
    }

    private static string Reference(string include)
    {
        return $"<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory){include}\" /></ItemGroup>";
    }

    private ProjectReferences Read(ProjectReferenceReader reader, string path)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.FullPath,
            Project: ProjectPath.From(path),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return ResultAssertions.ValueOf(reader.Read(request));
    }
}

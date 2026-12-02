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
/// Checks the cost of a large chain of imported files that many projects share: a file of the chain that cannot be read does
/// not restart the evaluation, and one project visits at most 1,000 Import elements in total, with one warning.
/// </summary>
public sealed class ImportBudgetTests : IDisposable
{
    private const int ImportElementBudget = 1_000;
    private const int ChainFiles = 64;
    private const int ImportsPerChainFile = 1_000;
    private const int SharedProjects = 300;
    private const int FinishBoundSeconds = 30;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_ChainThatImportsAMissingFile_EvaluatesTheProjectOnce()
    {
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            ProjectXml.Import("missing.props") + Reference("Lib\\Lib.csproj")));
        solution.WriteText("Lib/Lib.csproj", ProjectXml.Document());
        solution.WriteText("App/App.csproj", ProjectXml.Document());
        var run = new EvaluationRun();

        ProjectReferences references = Read(new ProjectReferenceReader(new ImportIndex(), run, followImports: true), "App/App.csproj");

        EvaluatedReads.Edges(references).ShouldBe(["Lib/Lib.csproj"]);
        EvaluatedReads.Findings(references, UnresolvedReferenceKind.ImportUnreadable).ShouldHaveSingleItem();
        run.PassCount.ShouldBe(1);
    }

    [Fact]
    public void Read_FilesWithMoreImportElementsThanTheBudget_StopsAtTheBudgetAndWarnsOnce()
    {
        // Two files of 600 Import elements each, whose conditions are false, so only the budget stops them. The second file
        // crosses the budget. The references after the imports are still read.
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            ProjectXml.Import("a.props") + ProjectXml.Import("b.props")));
        solution.WriteText("a.props", EvaluatedReads.PlainFile(SkippedImports("a", 600) + Reference("LibA\\LibA.csproj")));
        solution.WriteText("b.props", EvaluatedReads.PlainFile(SkippedImports("b", 600) + Reference("LibB\\LibB.csproj")));
        solution.WriteText("LibA/LibA.csproj", ProjectXml.Document());
        solution.WriteText("LibB/LibB.csproj", ProjectXml.Document());
        solution.WriteText("App/App.csproj", ProjectXml.Document());

        ProjectReferences references = EvaluatedReads.Read(solution, "App/App.csproj");

        EvaluatedReads.Edges(references).ShouldBe(["LibA/LibA.csproj", "LibB/LibB.csproj"], ignoreOrder: true);
        List<UnresolvedReference> budget = [.. EvaluatedReads.Findings(references, UnresolvedReferenceKind.ImportLimit)
            .Where(finding => finding.Reason.Contains("Import elements", StringComparison.Ordinal))];
        budget.ShouldHaveSingleItem().Reason.ShouldContain($"more than {ImportElementBudget} Import elements");
    }

    [Fact]
    public void Read_FilesWithImportElementsUpToTheBudget_DoNotWarn()
    {
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(
            ProjectXml.Import("a.props") + ProjectXml.Import("b.props")));
        solution.WriteText("a.props", EvaluatedReads.PlainFile(SkippedImports("a", 499)));
        solution.WriteText("b.props", EvaluatedReads.PlainFile(SkippedImports("b", 499)));
        solution.WriteText("App/App.csproj", ProjectXml.Document());

        ProjectReferences references = EvaluatedReads.Read(solution, "App/App.csproj");

        EvaluatedReads.Findings(references, UnresolvedReferenceKind.ImportLimit)
            .Where(finding => finding.Reason.Contains("Import elements", StringComparison.Ordinal))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Read_ManyProjectsSharingAChainOfLargeFiles_EvaluateEachProjectOnceWithinTheBound()
    {
        WriteLargeChain();
        for (int index = 0; index < SharedProjects; index++)
        {
            solution.WriteText($"p/{index}/P{index}.csproj", ProjectXml.Document());
        }

        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);

        bool finished = await WithinBound.FinishesAsync(
            () =>
            {
                for (int index = 0; index < SharedProjects; index++)
                {
                    Read(reader, $"p/{index}/P{index}.csproj");
                }
            },
            FinishBoundSeconds);

        finished.ShouldBeTrue($"the reads did not finish within {FinishBoundSeconds} seconds");
        run.PassCount.ShouldBe(SharedProjects);
    }

    private void WriteLargeChain()
    {
        solution.WriteText("Directory.Build.props", EvaluatedReads.PlainFile(ProjectXml.Import("c0.props")));
        for (int file = 0; file < ChainFiles; file++)
        {
            string next = file < ChainFiles - 1 ? ProjectXml.Import($"c{file + 1}.props") : string.Empty;
            int missing = ImportsPerChainFile - (file < ChainFiles - 1 ? 1 : 0);
            solution.WriteText($"c{file}.props", EvaluatedReads.PlainFile(next + MissingImports($"m{file}", missing)));
        }
    }

    private static string MissingImports(string prefix, int count)
    {
        return string.Concat(Enumerable.Range(0, count).Select(index => ProjectXml.Import($"m/{prefix}_{index}.props")));
    }

    private static string SkippedImports(string prefix, int count)
    {
        return string.Concat(Enumerable.Range(0, count).Select(index => $"<Import Project=\"m/{prefix}_{index}.props\" Condition=\"'$(Never)' == 'true'\" />"));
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

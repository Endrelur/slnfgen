using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using System.Diagnostics;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the bounds on the folders that a wildcard walks: the folders of one walk, its depth, the
/// folders of all walks of a run, and a folder that cannot be read. A walk past a bound adds no file and gives one WildcardLimit
/// finding. The trees are small, with small bounds, so the counts are checked, not the time.
/// </summary>
public sealed class WildcardWalkBudgetTests : IDisposable
{
    private const string Project = "A/A.csproj";

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void DefaultBounds_AreDerivedFromTheMatchCap()
    {
        WalkBudget.DefaultMaxDirectories.ShouldBe(100_000);
        WalkBudget.DefaultMaxEntries.ShouldBe(1_000_000);
        WalkBudget.DefaultMaxEvaluationEntries.ShouldBe(10_000_000);
        WalkBudget.DefaultMaxDepth.ShouldBe(128);
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, true)]
    public void Walk_ThatVisitsMoreFoldersThanTheBound_StopsWithNoFiles(int folders, bool stopped)
    {
        // The root counts as a folder: with 19 subfolders the walk visits 20 folders, the bound; with 20 it visits 21.
        folder.WriteText("tree/hit.x", string.Empty);
        for (int index = 0; index < folders; index++)
        {
            Directory.CreateDirectory(Full($"tree/d{index:D2}"));
        }

        WildcardMatches matches = Expander(new WalkBudget(maxDirectories: 20, maxEntries: 10_000, maxDepth: 128, maxEvaluationEntries: 1000)).Expand(Full("tree/**/*.x"), []);

        (matches.StopReason is not null).ShouldBe(stopped);
        matches.Files.Count.ShouldBe(stopped ? 0 : 1);
    }

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void Walk_DeeperThanTheBound_StopsWithNoFiles(int depth, bool stopped)
    {
        string chain = string.Concat(Enumerable.Repeat("d/", depth));
        folder.WriteText($"tree/{chain}hit.x", string.Empty);

        WildcardMatches matches = Expander(new WalkBudget(maxDirectories: 1000, maxEntries: 10_000, maxDepth: 5, maxEvaluationEntries: 1000)).Expand(Full("tree/**/*.x"), []);

        (matches.StopReason is not null).ShouldBe(stopped);
        matches.Files.Count.ShouldBe(stopped ? 0 : 1);
    }

    [Fact]
    public void Walks_OfOneEvaluation_ShareItsBudget_AndAnotherEvaluationHasItsOwn()
    {
        // Two distinct patterns over the same 15 folders: each walk reads 15 entries and its root, within its own bounds, but
        // the evaluation budget of 25 entries stops the second one. A thousand distinct patterns cannot each walk the bound. A second evaluation is charged
        // the same walk from the cache and still has its own budget.
        for (int index = 0; index < 14; index++)
        {
            Directory.CreateDirectory(Full($"tree/d{index:D2}"));
        }

        var budget = new WalkBudget(maxDirectories: 20, maxEntries: 10_000, maxDepth: 128, maxEvaluationEntries: 25);
        WildcardCache cache = new(maxMatches: 10)
        {
            Budget = budget
        };
        var first = new WalkAllowance(budget);
        var second = new WalkAllowance(budget);

        cache.Get(Full("tree/**/*.x"), [], first).StopReason.ShouldBeNull();
        cache.Get(Full("tree/**/*.y"), [], first).StopReason.ShouldNotBeNull();
        cache.Get(Full("tree/**/*.y"), [], second).StopReason.ShouldBeNull();
        cache.Get(Full("tree/**/*.x"), [], second).StopReason.ShouldNotBeNull();
        first.IsSpent.ShouldBeTrue();
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, true)]
    public void Walk_ThatReadsMoreEntriesThanTheBound_StopsWithNoFiles(int files, bool stopped)
    {
        // The root counts as an entry: with 19 files the walk reads 20 entries, the bound; with 20 it reads 21.
        for (int index = 0; index < files; index++)
        {
            folder.WriteText($"tree/f{index:D2}.x", string.Empty);
        }

        WildcardMatches matches = Expander(new WalkBudget(maxDirectories: 1000, maxEntries: 20, maxDepth: 128, maxEvaluationEntries: 1000)).Expand(Full("tree/*.y"), []);

        (matches.StopReason is not null).ShouldBe(stopped);
        matches.StopReason?.ShouldContain("more than 20 entries");
    }

    [Fact]
    public void Walk_ReadsNoFileOfAFolderThatThePatternCannotEnter()
    {
        // 50 files sit in a folder whose name does not match q*: the walk lists the root, sees the folder, and does not enter it.
        for (int index = 0; index < 50; index++)
        {
            folder.WriteText($"tree/many/f{index:D2}.x", string.Empty);
        }

        WildcardMatches matches = Expander(WalkBudget.Default()).Expand(Full("tree/q*/*.x"), []);

        matches.Entries.ShouldBe(2);
        matches.Files.ShouldBeEmpty();
    }

    [Fact]
    public void Walk_WithAnyFolders_EntersOnlyTheFoldersThatTheSegmentBeforeItMatches()
    {
        // tree/a*/**/*.x: the walk lists tree (3 entries), then a1, a1/d, a1/d/e and a2 (one entry each); zz does not match a*,
        // so neither it nor the folder below it is listed. With the root, 8 entries.
        folder.WriteText("tree/a1/d/e/hit.x", string.Empty);
        folder.WriteText("tree/a2/other.y", string.Empty);
        folder.WriteText("tree/zz/d/miss.x", string.Empty);

        WildcardMatches matches = Expander(WalkBudget.Default()).Expand(Full("tree/a*/**/*.x"), []);

        matches.Files.ShouldBeSamePathsAs([Full("tree/a1/d/e/hit.x")]);
        matches.Entries.ShouldBe(8);
    }

    [Fact]
    public void Walk_ThatMeetsAPathTooLong_StopsWithNoFilesInsteadOfFailing()
    {
        // Folders with 250-character names, 20 deep, make paths of more than 5,000 characters, past what the system takes. The
        // tree is made one relative folder at a time, as a tarball would carry it. The walk stops at the folder it cannot read.
        Assert.SkipWhen(OperatingSystem.IsWindows(), "the tree is made with python3");
        Assert.SkipUnless(PythonIsAvailable(), "python3 is not on the PATH, so the tree cannot be made");
        Directory.CreateDirectory(Full("tree"));
        Run("python3", "-c", $"import os\nos.chdir('{Full("tree")}')\nfor _ in range(20):\n    os.mkdir('n' * 250)\n    os.chdir('n' * 250)\nopen('hit.x', 'w').close()");
        try
        {
            WildcardMatches matches = Expander(new WalkBudget(maxDirectories: 1000, maxEntries: 10_000, maxDepth: 128, maxEvaluationEntries: 1000)).Expand(Full("tree/**/*.x"), []);

            matches.StopReason.ShouldNotBeNull();
            matches.Files.ShouldBeEmpty();
        }
        finally
        {
            Run("rm", "-rf", Full("tree"));
        }
    }

    [Fact]
    public void ImportAndReference_WalkingDeeperThanTheDefault_GiveOneWildcardLimitFindingEach()
    {
        // With the default bounds: a ** import and a ** ProjectReference over a chain of 129 folders are not expanded, and say so.
        string chain = string.Concat(Enumerable.Repeat("d/", WalkBudget.DefaultMaxDepth + 1));
        folder.WriteText($"deep/{chain}x.props", PlainFile("<ItemGroup><ProjectReference Include=\"../B/B.csproj\" /></ItemGroup>"));
        folder.WriteText("B/B.csproj", SdkProject(string.Empty));
        folder.WriteText(Project, SdkProject("""
            <Import Project="../deep/**/*.props" />
            <ItemGroup><ProjectReference Include="../deep/**/*.csproj" /></ItemGroup>
            """));

        ProjectReferences references = Read(folder, Project);

        Edges(references).ShouldBeEmpty();
        List<UnresolvedReference> findings = Findings(references, UnresolvedReferenceKind.WildcardLimit);
        findings.Count.ShouldBe(2);
        findings.ShouldAllBe(finding => finding.Reason.Contains("deeper than 128 folders", StringComparison.Ordinal));
    }

    private static WildcardExpander Expander(WalkBudget budget)
    {
        return new WildcardExpander(maxMatches: 10)
        {
            Budget = budget
        };
    }

    private static bool PythonIsAvailable()
    {
        try
        {
            using Process process = Process.Start(new ProcessStartInfo("python3", "--version") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })!;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static void Run(string program, params string[] arguments)
    {
        using Process process = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = false })!;
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }

    private string Full(string relative)
    {
        return ProjectPath.From(folder.FullPath).Combine(relative).Value;
    }
}

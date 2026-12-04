using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the wildcard imports (spec scenarios 53 to 60): the expansion through the disk, the order of the matched
/// files, the empty match, the self and chain skip, the limits, the symbolic links, and the cost of a pattern shared by projects.
/// The order and the empty match are also checked against MSBuild in scripts/tests/test-wildcard-import-order.sh.
/// </summary>
public sealed class WildcardImportTests : IDisposable
{
    private const string Project = "A/A.csproj";
    private const int HostileFiles = 100_000;

    // The read of 100,000 files takes a few seconds on Linux; the bound is generous, and the cap stops the walk before the end.
    private const int BoundSeconds = 120;

    private readonly TempDirectory solution = new();
    private readonly TempDirectory outsideFolder = new();

    /// <summary>
    /// Writes the library project that most tests reference.
    /// </summary>
    public WildcardImportTests()
    {
        solution.WriteText("Extra/Extra.csproj", SdkProject(string.Empty));
        solution.WriteText("A/A.csproj", SdkProject(string.Empty));
    }

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
        outsideFolder.Dispose();
    }

    [Fact]
    public void WildcardOnTheO6Shape_ReadsTheMatchedFile()
    {
        // The root Directory.Build.props imports build/*.props, and build/refs.props adds Extra: the closure of A is A, Extra (O6).
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/refs.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void MatchedFiles_AreReadInCaseInsensitiveOrdinalOrderOfTheirFullPath()
    {
        // O7: alpha.props sets Last to alpha and Zeta.props sets it to Zeta. MSBuild reads them in case-insensitive order, so the
        // last one read is Zeta, and A's reference follows it. The ordinal order would read Zeta first and give alpha.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/alpha.props", PlainFile("<PropertyGroup><Last>alpha</Last></PropertyGroup>"));
        solution.WriteText("build/Zeta.props", PlainFile("<PropertyGroup><Last>Zeta</Last></PropertyGroup>"));
        solution.WriteText("alpha/alpha.csproj", SdkProject(string.Empty));
        solution.WriteText("Zeta/Zeta.csproj", SdkProject(string.Empty));
        solution.WriteText(Project, SdkProject("<ItemGroup><ProjectReference Include=\"../$(Last)/$(Last).csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Zeta/Zeta.csproj"]);
    }

    [Fact]
    public void WildcardThatMatchesNothing_ImportsNothingAndReportsNothing()
    {
        // Scenario 55: the oracle evaluates the same project without error, and so does slnfgen, with no finding.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)nothing/*.props\" />"));
        solution.WriteText(Project, SdkProject("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void WildcardMatchingTheImportingFile_SkipsItWithoutACycleFinding()
    {
        // Scenario 56: the root Directory.Build.props imports *.props in its own folder. The match of itself is skipped; Shared.props is
        // read, and no cycle is reported for the self match.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)*.props\" />"));
        solution.WriteText("Shared.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Findings(references, UnresolvedReferenceKind.ImportCycle).ShouldBeEmpty();
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void WildcardMatchingAFileOnTheChain_SkipsItAndReadsTheOthers()
    {
        // build/a.props imports *.props in its own folder: it matches itself, which is on the chain, and b.props, which is read once.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/a.props\" />"));
        solution.WriteText("build/a.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)*.props\" />"));
        solution.WriteText("build/b.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Findings(references, UnresolvedReferenceKind.ImportCycle).ShouldBeEmpty();
    }

    [Fact]
    public async Task WildcardWith100000MatchingFiles_IsCappedWithOneFindingAndReadsNone()
    {
        // Writing so many files takes minutes on Windows (the Infrastructure project took 5m08s on the Windows runner). The
        // cap itself is tested on every platform by the expander tests, with a small cap.
        PlatformSkips.SkipOnWindows("it writes more than 10,000 files, which takes minutes on Windows");
        // Scenario 57, the hostile shape: 100,000 matches are more than the 50,000 cap, so nothing is read, the walk stops at the
        // cap, and one finding names the pattern.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        for (int index = 1; index <= HostileFiles; index++)
        {
            solution.WriteText($"build/Lib{index:D6}.props", "<Project />");
        }

        ProjectReferences? references = null;
        bool finished = await WithinBound.FinishesAsync(() => references = Read(solution, Project), BoundSeconds);

        finished.ShouldBeTrue($"the read of {HostileFiles} matching files did not finish within {BoundSeconds} seconds");
        Edges(references!).ShouldBeEmpty();
        UnresolvedReference finding = Findings(references!, UnresolvedReferenceKind.WildcardLimit).ShouldHaveSingleItem();
        finding.Reason.ShouldContain("more than 50000 files");
        finding.Reason.ShouldContain("*.props");
    }

    [Fact]
    public void WildcardWithMoreSegmentsThanTheMatcherTakes_IsNotExpandedAndReported()
    {
        // Scenario 57: more than 64 segments after the first wildcard: not expanded, one finding that says so, and no file read.
        // The matcher takes at most 64 segments from the first wildcard on. Written as literals, so that a change of the
        // limit is a failing test: 64 repeats of "*/" and the file name are 65 segments, one over the limit.
        string deep = string.Concat(Enumerable.Repeat("*/", 64)) + "*.props";
        solution.WriteText("Directory.Build.props", PlainFile($"<Import Project=\"$(MSBuildThisFileDirectory)build/{deep}\" />"));
        solution.WriteText("build/x/refs.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.WildcardLimit)
            .ShouldContain(finding => finding.Reason.Contains("segments", StringComparison.Ordinal));
    }

    [Fact]
    public void EachMatchedFile_CountsTowardTheSixtyFourImports()
    {
        // Scenario 58: the root Directory.Build.props is the first import, so 63 matched files are read and the rest are not, with the
        // finding that names the limit. The 70 files each reference a project; the first 63 in import order are the edges.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        for (int index = 0; index < 70; index++)
        {
            solution.WriteText($"build/P{index:D2}.props", PlainFile($"<ItemGroup><ProjectReference Include=\"../Ref{index:D2}/Ref{index:D2}.csproj\" /></ItemGroup>"));
            solution.WriteText($"Ref{index:D2}/Ref{index:D2}.csproj", SdkProject(string.Empty));
        }

        ProjectReferences references = Read(solution, Project);

        Edges(references).Count.ShouldBe(63);
        Edges(references).Any(path => string.Equals(path, "Ref00/Ref00.csproj", StringComparison.Ordinal)).ShouldBeTrue();
        Edges(references).Any(path => string.Equals(path, "Ref63/Ref63.csproj", StringComparison.Ordinal)).ShouldBeFalse();
        Findings(references, UnresolvedReferenceKind.ImportLimit)
            .ShouldContain(finding => finding.Reason.Contains("64 files", StringComparison.Ordinal));
    }

    [Fact]
    public void NestedWildcardImports_StopAtTheDepthLimit()
    {
        // Scenario 58: each level imports the next level through a wildcard, so the depth limit (16) stops the chain, with its finding.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)L01/*.props\" />"));
        for (int level = 1; level <= 20; level++)
        {
            string next = $"$(MSBuildThisFileDirectory)../L{level + 1:D2}/*.props";
            solution.WriteText($"L{level:D2}/L{level:D2}.props", PlainFile($"<Import Project=\"{next}\" /><ItemGroup><ProjectReference Include=\"../Ref{level:D2}/Ref{level:D2}.csproj\" /></ItemGroup>"));
            solution.WriteText($"Ref{level:D2}/Ref{level:D2}.csproj", SdkProject(string.Empty));
        }

        ProjectReferences references = Read(solution, Project);

        Edges(references).Count.ShouldBeGreaterThan(0);
        Edges(references).Count.ShouldBeLessThan(20);
        Findings(references, UnresolvedReferenceKind.ImportLimit)
            .ShouldContain(finding => finding.Reason.Contains("16 levels", StringComparison.Ordinal));
    }

    [Fact]
    public void MatchedFileOverTheSizeLimit_IsNotReadAndIsReported()
    {
        // Scenario 58: the 10 MB limit of an imported file applies to a matched file, and the other matches are still read.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/ok.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        SpecialFiles.CreateSparseFile(Path.Combine(solution.FullPath, "build", "big.props"), 11L * 1024 * 1024);

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Findings(references, UnresolvedReferenceKind.ImportUnreadable).ShouldNotBeEmpty();
    }

    [Fact]
    public void ImportElementsOfMatchedFiles_CountTowardTheBudgetOfTheProject()
    {
        // Scenario 58: 30 matched files of 40 conditional Import elements are 1,200 elements, over the 1,000 of the project walk, so the
        // rest are not visited and the finding names the budget.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        string imports = string.Concat(Enumerable.Range(1, 40).Select(_ => "<Import Project=\"never.props\" Condition=\"'$(NeverSet)' == 'x'\" />"));
        for (int index = 0; index < 30; index++)
        {
            solution.WriteText($"build/F{index:D2}.props", PlainFile(imports));
        }

        ProjectReferences references = Read(solution, Project);

        Findings(references, UnresolvedReferenceKind.ImportLimit)
            .ShouldContain(finding => finding.Reason.Contains("1000 Import elements", StringComparison.Ordinal));
    }

    [Fact]
    public void MatchedSymbolicLink_IsNotReadAndIsCountedInOneFinding()
    {
        // Scenario 59: the link is a match of the pattern, so it is counted, and its target (outside the pattern) is not read through it.
        FileGuardRuns.SkipUnlessLinux();

        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/real.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        solution.WriteText("other/target.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        SpecialFiles.CreateSymlink(Path.Combine(solution.FullPath, "build", "link.props"), Path.Combine(solution.FullPath, "other", "target.props"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Findings(references, UnresolvedReferenceKind.ImportUndecided)
            .ShouldContain(finding => finding.Reason.Contains("1 of the files", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MatchedFifo_IsNotReadAndTheImportCompletes()
    {
        // A named pipe is not a regular file: it is refused before it is opened, so the read cannot block on it.
        FileGuardRuns.SkipUnlessLinux();

        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/real.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        SpecialFiles.CreateFifo(Path.Combine(solution.FullPath, "build", "pipe.props"));

        ProjectReferences? references = null;
        bool finished = await WithinBound.FinishesAsync(() => references = Read(solution, Project), BoundSeconds);

        finished.ShouldBeTrue("the read of a matched named pipe did not finish");
        Edges(references!).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Findings(references!, UnresolvedReferenceKind.ImportUnreadable).ShouldNotBeEmpty();
    }

    [Fact]
    public void MatchedFolder_IsNotImported()
    {
        // A folder whose name matches is not a file: nothing is imported from it, and nothing is reported.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/Folder.props/inner.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, Project);

        Edges(references).ShouldBeEmpty();
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public async Task LoopOfSymbolicLinks_IsNotFollowed_AndTheWalkFinishes()
    {
        // A link to the folder that holds it would make a walk loop: the walk never follows a link, so the real file is read once.
        FileGuardRuns.SkipUnlessLinux();

        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/**/*.props\" />"));
        solution.WriteText("build/real.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        SpecialFiles.CreateSymlink(Path.Combine(solution.FullPath, "build", "loop"), Path.Combine(solution.FullPath, "build"));

        ProjectReferences? references = null;
        bool finished = await WithinBound.FinishesAsync(() => references = Read(solution, Project), BoundSeconds);

        finished.ShouldBeTrue("the walk over a symbolic link loop did not finish");
        Edges(references!).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
    }

    [Fact]
    public void WildcardReachingOutsideTheSolution_IsReadLikeALiteralImport()
    {
        // The rule for a path outside the solution is the literal import's: the file is read, and a failure names only its path. The
        // wildcard reads the same file as the literal does.
        string outsideFile = Path.Combine(outsideFolder.FullPath, "outside.props");
        outsideFolder.WriteText("outside.props", PlainFile($"<ItemGroup><ProjectReference Include=\"{solution.FullPath}/Extra/Extra.csproj\" /></ItemGroup>"));
        solution.WriteText("Literal/Literal.csproj", SdkProject($"<Import Project=\"{outsideFile}\" />"));
        solution.WriteText("Wild/Wild.csproj", SdkProject($"<Import Project=\"{outsideFolder.FullPath}/*.props\" />"));

        ProjectReferences literal = Read(solution, "Literal/Literal.csproj");
        ProjectReferences wild = Read(solution, "Wild/Wild.csproj");

        Edges(wild).ShouldBeSamePathsAs(Edges(literal));
        Edges(wild).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
    }

    [Fact]
    public void MatchedOutsideFileOverTheLimit_GivesTheGenericPhraseWithoutItsSize()
    {
        // The checklist of the security adversary: a file outside the solution that a wildcard reaches is read like a literal import, and
        // when it fails, the finding says only that it could not be read in the generic words, not its size or its kind.
        outsideFolder.WriteText("outside.props", PlainFile(string.Empty));
        // The size is 11 MB in bytes, an eight-digit number that a temporary path cannot contain by chance (the path may hold "11").
        const long size = 11L * 1024 * 1024;
        SpecialFiles.CreateSparseFile(Path.Combine(outsideFolder.FullPath, "big.props"), size);
        solution.WriteText("Wild/Wild.csproj", SdkProject($"<Import Project=\"{outsideFolder.FullPath}/*.props\" />"));

        ProjectReferences references = Read(solution, "Wild/Wild.csproj");

        UnresolvedReference finding = Findings(references, UnresolvedReferenceKind.ImportUnreadable).ShouldHaveSingleItem();
        finding.Reason.ShouldNotContain("bytes");
        finding.Reason.ShouldNotContain(size.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void Pattern_IsExpandedOncePerRun_WhateverTheNumberOfProjects()
    {
        // Scenario 60: two projects in one run share the root import; the pattern is walked once, and the cache answers the second.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)build/*.props\" />"));
        solution.WriteText("build/refs.props", PlainFile("<ItemGroup><ProjectReference Include=\"../Extra/Extra.csproj\" /></ItemGroup>"));
        solution.WriteText("B/B.csproj", SdkProject(string.Empty));
        var run = new EvaluationRun();

        ProjectReferences first = DimensionReads.Read(solution, run, Project);
        ProjectReferences second = DimensionReads.Read(solution, run, "B/B.csproj");

        Edges(first).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        Edges(second).ShouldBeSamePathsAs(["Extra/Extra.csproj"]);
        run.Wildcards.Expansions.ShouldBe(1);
    }
}

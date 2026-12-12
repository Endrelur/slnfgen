using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the bounds on a wildcard before it reaches the disk: the reference length limit applies to a literal Include too,
/// consecutive <c>**</c> segments count as one, and a pattern or an Exclude with more than 64 segments is not expanded.
/// </summary>
public sealed class WildcardComplexityTests : IDisposable
{
    private const string AppProject = "App/App.csproj";
    private const int FinishBoundSeconds = 5;
    private const int SegmentCap = 64;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_IncludeWithThirteenHundredDoubleStars_MatchesAsOneDoubleStar()
    {
        string pattern = "..\\" + string.Concat(Enumerable.Repeat("**\\", 1_300)) + "Lib*.csproj";
        solution.WriteText("Lib/Lib.csproj", ProjectXml.Document());
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(Reference(pattern)));

        ProjectReferences references = EvaluatedReads.Read(solution, AppProject);

        EvaluatedReads.Edges(references).ShouldBe(["Lib/Lib.csproj"]);
        EvaluatedReads.Findings(references, UnresolvedReferenceKind.WildcardLimit).ShouldBeEmpty();
    }

    [Fact]
    public void Read_IncludeWithMoreSegmentsThanTheCap_IsNotExpandedAndWarns()
    {
        string pattern = "..\\" + string.Concat(Enumerable.Repeat("*\\", SegmentCap + 1)) + "*.csproj";
        solution.WriteText("Lib/Lib.csproj", ProjectXml.Document());
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(Reference(pattern)));

        ProjectReferences references = EvaluatedReads.Read(solution, AppProject);

        EvaluatedReads.Edges(references).ShouldBeEmpty();
        UnresolvedReference finding = EvaluatedReads.Findings(references, UnresolvedReferenceKind.WildcardLimit).ShouldHaveSingleItem();
        finding.Reason.ShouldContain("too complex");
        finding.Reason.ShouldContain("64 segments");
    }

    [Fact]
    public void Read_IncludeAtTheSegmentCap_IsExpanded()
    {
        // The cap counts the segments from the first wildcard on: 63 folders and the file name.
        string folders = string.Concat(Enumerable.Repeat("d/", SegmentCap - 1));
        string pattern = "..\\W\\" + string.Concat(Enumerable.Repeat("*\\", SegmentCap - 1)) + "*.csproj";
        solution.WriteText($"W/{folders}Lib.csproj", ProjectXml.Document());
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(Reference(pattern)));

        ProjectReferences references = EvaluatedReads.Read(solution, AppProject);

        EvaluatedReads.Edges(references).ShouldBe([$"W/{folders}Lib.csproj"]);
    }

    [Fact]
    public void Read_ExcludeWithMoreSegmentsThanTheCap_KeepsTheWildcardUnexpandedAndWarns()
    {
        string exclude = string.Concat(Enumerable.Repeat("*\\", SegmentCap + 1)) + "*.csproj";
        solution.WriteText("Lib/Lib.csproj", ProjectXml.Document());
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(
            $"<ItemGroup><ProjectReference Include=\"..\\Lib\\*.csproj\" Exclude=\"{exclude}\" /></ItemGroup>"));

        ProjectReferences references = EvaluatedReads.Read(solution, AppProject);

        EvaluatedReads.Edges(references).ShouldBeEmpty();
        EvaluatedReads.Findings(references, UnresolvedReferenceKind.WildcardLimit).ShouldHaveSingleItem().Reason.ShouldContain("too complex");
    }

    [Fact]
    public async Task Read_LiteralIncludeOfFiftyThousandDoubleStars_IsTooLongWithinTheBound()
    {
        string pattern = string.Join('/', Enumerable.Repeat("**", 50_000)) + "/*.zzz";
        solution.WriteText("App/d0/f.zzz", "x");
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(Reference(pattern)));
        ProjectReferences? references = null;

        bool finished = await WithinBound.FinishesAsync(() => references = EvaluatedReads.Read(solution, AppProject), FinishBoundSeconds);

        finished.ShouldBeTrue($"the read did not finish within {FinishBoundSeconds} seconds");
        EvaluatedReads.Edges(references!).ShouldBeEmpty();
        EvaluatedReads.Findings(references!, UnresolvedReferenceKind.TooLong).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Read_LiteralIncludeOfTwentyThousandSegmentsInAnImportedFile_IsNotFollowedWithinTheBound()
    {
        string pattern = string.Join('/', Enumerable.Repeat("*", 20_000)) + "/*.csproj";
        solution.WriteText("Directory.Build.targets", EvaluatedReads.PlainFile(Reference(pattern)));
        solution.WriteText(AppProject, EvaluatedReads.SdkProject(string.Empty));
        ProjectReferences? references = null;

        bool finished = await WithinBound.FinishesAsync(() => references = EvaluatedReads.Read(solution, AppProject), FinishBoundSeconds);

        finished.ShouldBeTrue($"the read did not finish within {FinishBoundSeconds} seconds");
        EvaluatedReads.Edges(references!).ShouldBeEmpty();
        EvaluatedReads.Findings(references!, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldHaveSingleItem().Reason.ShouldContain("longer than 4096 characters");
    }

    private static string Reference(string include)
    {
        return $"<ItemGroup><ProjectReference Include=\"{include}\" /></ItemGroup>";
    }
}

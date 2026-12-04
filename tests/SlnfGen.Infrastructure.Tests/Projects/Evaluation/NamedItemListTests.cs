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
/// Checks named item lists: a ProjectReference that includes or excludes <c>@(Name)</c> reads a list of any item type,
/// declared in any file of the project, with its Include and Remove applied in document order. The expected closures are the
/// MSBuild oracle's on the same repositories (<c>scripts/msbuild_closure.py --union Configuration=Debug,Release</c>).
/// </summary>
public sealed class NamedItemListTests : IDisposable
{
    private const string Project = "A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Writes the three library projects that the lists name.
    /// </summary>
    public NamedItemListTests()
    {
        foreach (string lib in new[] { "L1", "L2", "L3" })
        {
            solution.WriteText($"libs/{lib}/{lib}.csproj", SdkProject(string.Empty));
        }
    }

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void ExcludeList_WithARemove_ExcludesOnlyWhatIsLeft()
    {
        // Scenario 39, the O9 repository: the oracle gives A, L2, L3; 0.2.0 dropped the Remove and gave A, L3, silently.
        WriteItems("""
            <Skip Include="../libs/L1/L1.csproj;../libs/L2/L2.csproj" />
            <Skip Remove="../libs/L2/L2.csproj" />
            <ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
    }

    [Fact]
    public void IncludeList_WithAWildcardAndARemove_FollowsWhatIsLeft()
    {
        // Scenario 40, the O8 repository: the oracle gives A, L1, L3; 0.2.0 gave A with GEN006 "item lists are not evaluated".
        WriteItems("""
            <Libs Include="../libs/**/*.csproj" />
            <Libs Remove="../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L3/L3.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("@(Libs->'%(FullPath)')")]
    [InlineData("@(Libs, ';')")]
    [InlineData("%(Libs.Identity)")]
    [InlineData("@(Libs)x.csproj")]
    [InlineData("@(ProjectReference)")]
    public void IncludeList_WithATransformOrMetadata_StaysUndecided(string include)
    {
        // Scenario 41: the oracle follows L1 for the transform, but transforms are not evaluated: no edge, one GEN006.
        WriteItems($"""
            <Libs Include="../libs/L1/L1.csproj" />
            <ProjectReference Include="{include}" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Count.ShouldBe(1);
    }

    [Fact]
    public void ListUpdate_ChangesNothing()
    {
        // Scenario 42: the oracle gives A, L1; an Update never adds or removes an item of the list.
        WriteItems("""
            <Libs Include="../libs/L1/L1.csproj" />
            <Libs Update="../libs/L1/L1.csproj" Kind="x" />
            <Libs Update="../libs/L2/L2.csproj" Kind="y" />
            <ProjectReference Include="@(Libs)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void ListOfTheBody_ReadByAnImportedTargetsFile_IsResolvedAgainstTheProjectFolder()
    {
        // Scenario 89, the O13 repository: the oracle gives Gen, Lib; 0.2.0 gave Lib with GEN006 "item lists are not evaluated".
        solution.WriteText("Directory.Build.targets", PlainFile("<Import Project=\"eng/MSBuild/Analyzers.targets\" />"));
        solution.WriteText("eng/MSBuild/Analyzers.targets", PlainFile(
            "<ItemGroup><ProjectReference Include=\"@(AnalyzerReference)\" ReferenceOutputAssembly=\"false\" /></ItemGroup>"));
        solution.WriteText("src/Lib/Lib.csproj", SdkProject("<ItemGroup><AnalyzerReference Include=\"..\\Gen\\Gen.csproj\" /></ItemGroup>"));
        solution.WriteText("src/Gen/Gen.csproj", SdkProject(string.Empty));

        ProjectReferences references = Read(solution, "src/Lib/Lib.csproj");

        Sorted(references).ShouldBe(["src/Gen/Gen.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void ListOfTheBody_ReadInDirectoryBuildProps_IsEmptyThere()
    {
        // Scenario 90: Directory.Build.props is evaluated before the body, so the oracle gives Lib alone, with no finding due.
        solution.WriteText("Directory.Build.props", PlainFile(
            "<ItemGroup><ProjectReference Include=\"@(AnalyzerReference)\" ReferenceOutputAssembly=\"false\" /></ItemGroup>"));
        solution.WriteText("src/Lib/Lib.csproj", SdkProject("<ItemGroup><AnalyzerReference Include=\"..\\Gen\\Gen.csproj\" /></ItemGroup>"));
        solution.WriteText("src/Gen/Gen.csproj", SdkProject(string.Empty));

        ProjectReferences references = Read(solution, "src/Lib/Lib.csproj");

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void SharedTargetsFile_GivesEachProjectItsOwnList_InOneRun()
    {
        // Scenario 91: the oracle gives One -> GenA, Two -> GenB, None -> nothing; the run is shared, as in a product run.
        solution.WriteText("Directory.Build.targets", PlainFile("<Import Project=\"eng/Analyzers.targets\" />"));
        solution.WriteText("eng/Analyzers.targets", PlainFile(
            "<ItemGroup><ProjectReference Include=\"@(AnalyzerReference)\" ReferenceOutputAssembly=\"false\" /></ItemGroup>"));
        solution.WriteText("src/One/One.csproj", SdkProject("<ItemGroup><AnalyzerReference Include=\"..\\GenA\\GenA.csproj\" /></ItemGroup>"));
        solution.WriteText("src/Two/Two.csproj", SdkProject("<ItemGroup><AnalyzerReference Include=\"..\\GenB\\GenB.csproj\" /></ItemGroup>"));
        solution.WriteText("src/None/None.csproj", SdkProject(string.Empty));
        var run = new EvaluationRun();

        ProjectReferences one = DimensionReads.Read(solution, run, "src/One/One.csproj");
        ProjectReferences two = DimensionReads.Read(solution, run, "src/Two/Two.csproj");
        ProjectReferences none = DimensionReads.Read(solution, run, "src/None/None.csproj");

        DimensionReads.Sorted(one).ShouldBe(["src/GenA/GenA.csproj"]);
        DimensionReads.Sorted(two).ShouldBe(["src/GenB/GenB.csproj"]);
        DimensionReads.Sorted(none).ShouldBeEmpty();
        Findings(none, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void ListRead_SeesOnlyTheItemsDeclaredAboveIt_InDocumentOrderAcrossImports()
    {
        // MSBuild evaluates static items in document order with each import in place: the oracle gives A, L1.
        solution.WriteText(Project, SdkProject("""
            <ItemGroup>
              <ProjectReference Include="@(Libs)" />
              <Libs Include="../libs/L1/L1.csproj" />
            </ItemGroup>
            <Import Project="reads.targets" />
            <ItemGroup><Libs Include="../libs/L2/L2.csproj" /></ItemGroup>
            """));
        solution.WriteText("A/reads.targets", PlainFile("""
            <ItemGroup>
              <Other Include="@(Libs)" />
              <ProjectReference Include="@(Other)" Exclude="../libs/L3/L3.csproj" />
            </ItemGroup>
            """));

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void ListCondition_ReadsAPropertyOfAnImportedFile_AndAListOfAnImportedFile()
    {
        // The list's condition reads a property that only an import of Directory.Build.props defines, and a second list is
        // declared in a file that holds nothing else: both files must stay on the slice. The oracle gives A, L1, L3.
        solution.WriteText("Directory.Build.props", PlainFile("<Import Project=\"eng/flags.props\" />"));
        solution.WriteText("eng/flags.props", PlainFile("<PropertyGroup><UseL1>true</UseL1></PropertyGroup>"));
        solution.WriteText("A/lists.props", PlainFile("<ItemGroup><Imported Include=\"../libs/L3/L3.csproj\" /></ItemGroup>"));
        solution.WriteText(Project, SdkProject("""
            <Import Project="lists.props" />
            <ItemGroup>
              <Libs Include="../libs/L1/L1.csproj" Condition="'$(UseL1)' == 'true'" />
              <ProjectReference Include="@(Libs);@(Imported)" />
            </ItemGroup>
            """));

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj", "libs/L3/L3.csproj"]);
    }

    [Fact]
    public void ListOfLists_WithARemoveByList_FollowsWhatIsLeft()
    {
        // The oracle gives A, L2, L3.
        WriteItems("""
            <Base Include="../libs/L1/L1.csproj;../libs/L2/L2.csproj" />
            <Skip Include="../libs/L1/L1.csproj" />
            <Libs Include="@(Base);../libs/L3/L3.csproj" />
            <Libs Remove="@(Skip)" />
            <ProjectReference Include="@(Libs)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
    }

    [Fact]
    public void ListWildcard_WithAnExcludeAndAWildcardRemove_FollowsWhatIsLeft()
    {
        // The oracle gives A, L1.
        WriteItems("""
            <Libs Include="../libs/**/*.csproj" Exclude="../libs/L3/**" />
            <Libs Remove="../libs/L2/**" />
            <ProjectReference Include="@(Libs)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void ListThatReadsItself_GrowsAsInMSBuild_AndGivesEachEdgeOnce()
    {
        // The oracle gives A, L1: the list holds L1 four times.
        WriteItems("""
            <Libs Include="../libs/L1/L1.csproj" />
            <Libs Include="@(Libs);@(Libs)" />
            <Libs Include="@(Libs);@(Libs)" />
            <ProjectReference Include="@(Libs)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void ListItem_WithAnUndecidedCondition_IsFollowedAndReported_ButNotExcluded()
    {
        // On doubt a reference is kept: the undecided item is followed by the Include and not used by the Exclude.
        WriteItems("""
            <Maybe Include="../libs/L1/L1.csproj" Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))" />
            <ProjectReference Include="@(Maybe)" />
            <ProjectReference Include="../libs/L2/L2.csproj" Exclude="@(Maybe)" />
            <ProjectReference Include="../libs/L1/L1.csproj" Exclude="@(Maybe)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldNotBeEmpty();
    }

    [Fact]
    public void ListRemove_WithAnUndecidedCondition_DoesNotMakeTheExcludeDropAReference()
    {
        // L2 may or may not be removed from Skip, so the Exclude does not drop it; L1 is surely excluded.
        WriteItems("""
            <Skip Include="../libs/L1/L1.csproj;../libs/L2/L2.csproj" />
            <Skip Remove="../libs/L2/L2.csproj" Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))" />
            <ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
    }

    [Fact]
    public void ListThatDoublesItself_StopsAtTheEntryCap_AndIsReported()
    {
        // Hostile: each line doubles the list, so 20 lines would make 2^20 entries; the cap keeps the evaluation bounded, and
        // the reader of a list beyond the cap follows none of it and reports it.
        string doubling = string.Concat(Enumerable.Repeat("<Libs Include=\"@(Libs);@(Libs)\" />\n", 20));
        WriteItems("<Libs Include=\"../libs/L1/L1.csproj\" />\n" + doubling + "<ProjectReference Include=\"@(Libs)\" />");

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldContain(finding => finding.Reason.Contains("50000", StringComparison.Ordinal));
    }

    [Fact]
    public void ListRemove_WithAPatternOfTooManySegments_IsNotAppliedAndIsReported()
    {
        // Hostile: a Remove pattern beyond the matcher's segment limit is not matched; the entry stays, and it is reported.
        // The matcher takes at most 64 segments from the first wildcard on. Written as literals, so that a change of the
        // limit is a failing test: 64 repeats of "*/" and the file name are 65 segments, one over the limit.
        string deep = string.Concat(Enumerable.Repeat("*/", 64)) + "*.csproj";
        WriteItems($"""
            <Libs Include="../libs/L1/L1.csproj" />
            <Libs Remove="{deep}" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldNotBeEmpty();
    }

    [Fact]
    public void ListRemove_WithAPathologicalStarPattern_MatchesLikeMSBuild()
    {
        // Hostile: many stars against a long name; the matcher keeps one backtrack point, so this is linear per segment.
        string longName = new('a', 4000);
        string stars = string.Concat(Enumerable.Repeat("*a", 200)) + "*b";
        WriteItems($"""
            <Libs Include="../libs/{longName}.csproj;../libs/L1/L1.csproj" />
            <Libs Remove="../libs/{stars}.csproj" />
            <ProjectReference Include="@(Libs)" Exclude="../libs/{longName}.csproj" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void ListsWithCyclicTransforms_StayUndecided_AndEndTheEvaluation()
    {
        // Hostile: two lists that transform each other; transforms are never evaluated, so nothing loops.
        WriteItems("""
            <First Include="@(Second->'%(Identity)')" />
            <Second Include="@(First->'%(Identity)')" />
            <ProjectReference Include="@(First)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldNotBeEmpty();
    }

    [Fact]
    public void ListItems_AreNotEvaluated_WhenNoReferenceReadsTheirList()
    {
        // The items wait for a reference that reads their list; the only reader is in a group that is false, so the
        // undecided condition of the item is never read and reports nothing. A project that only imports a reader pays nothing.
        WriteItems("""
            <Maybe Include="../libs/L1/L1.csproj" Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))" />
            </ItemGroup>
            <ItemGroup Condition="'$(NoSuchProperty)' == 'set'">
            <ProjectReference Include="@(Maybe)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void IncludeOfAListWhoseExcludeIsUndecided_IsKeptByALaterExcludeOfTheList()
    {
        // The 999 removals spend 999,000 of the 1,000,000 comparisons, so 1,000 are left. The Exclude of 1,001 patterns cannot be
        // decided, so the entries of Other are uncertain and are not excluded from it. A certain entry would give 1,000 patterns,
        // which the 1,000 left do pay for, and then the later Exclude would drop L1.
        string entries = string.Join(';', ["../libs/L1/L1.csproj", .. Enumerable.Range(1, 999).Select(index => $"../n{index}/x.csproj")]);
        string patterns = string.Join(';', Enumerable.Range(1, 1001).Select(index => $"../p{index}/x.csproj"));
        string removals = string.Concat(Enumerable.Range(1, 999).Select(index => $"<Many Remove=\"../nothing{index}/x.csproj\" />\n"));
        WriteItems($"""
            <Many Include="{entries}" />
            {removals}<Other Include="@(Many)" Exclude="{patterns}" />
            <ProjectReference Include="../libs/L1/L1.csproj" Exclude="@(Other)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void IncludeOfAWildcardListUnderAnUndecidedCondition_IsNotExcludedByALaterExclude()
    {
        // The wildcard entry is added under an undecided condition, so it is uncertain: its pattern is not an Exclude, and L1 stays.
        WriteItems("""
            <Libs Include="../libs/**/*.csproj" />
            <Maybe Include="@(Libs)" Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))" />
            <ProjectReference Include="../libs/L1/L1.csproj" Exclude="@(Maybe)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj"]);
    }

    [Fact]
    public void RemoveOfAWildcardWithExcludes_LeavesTheRemovedEntriesUncertainAndFollowed()
    {
        // A wildcard with an Exclude may not match everything it names, so its removal may only mark the entries uncertain. The
        // entries stay in the list, and the Include of the list still follows both.
        WriteItems("""
            <Skip Include="../libs/L1/L1.csproj;../libs/L2/L2.csproj" />
            <Pick Include="../libs/**/*.csproj" Exclude="../libs/L3/**" />
            <Skip Remove="@(Pick)" />
            <ProjectReference Include="@(Skip)" />
            """);

        Sorted(Read(solution, Project)).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj"]);
    }

    [Fact]
    public void RemovalThatCostsExactlyTheComparisonsLeft_IsApplied()
    {
        // 999 removals of a 1,000-entry list spend 999,000 of the 1,000,000 comparisons. The removal of Many1 costs the last 1,000,
        // which the budget covers exactly, so it is applied: 999 entries remain.
        string entries = string.Join(';', Enumerable.Range(1, 1000).Select(index => $"../libs/Many{index}/Many{index}.csproj"));
        string removals = string.Concat(Enumerable.Range(1, 999).Select(index => $"<Libs Remove=\"../nothing{index}/x.csproj\" />\n"));
        WriteItems($"""
            <Libs Include="{entries}" />
            {removals}<Libs Remove="../libs/Many1/Many1.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        string[] expected = [.. Enumerable.Range(2, 999).Select(index => $"libs/Many{index}/Many{index}.csproj").Order(StringComparer.Ordinal)];
        Sorted(Read(solution, Project)).ShouldBe(expected);
    }

    [Fact]
    public void ListOfExactlyTheEntryCap_IsFollowed()
    {
        // The cap is 50,000 entries per evaluation. A list of 50,000 entries is within it, so it is followed and not reported.
        string entries = string.Join(';', Enumerable.Repeat("L.csproj", 50_000));
        WriteItems($"<Big Include=\"{entries}\" />\n<ProjectReference Include=\"@(Big)\" />");

        ProjectReferences references = Read(solution, Project);

        Sorted(references).Distinct(StringComparer.Ordinal).ToList().ShouldBe(["A/L.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void ListOneEntryOverTheCap_IsNotDecided_AndIsReported()
    {
        // One entry past the cap of 50,000: the list is not decided, so nothing is followed from it, and the finding names the cap.
        string entries = string.Join(';', Enumerable.Repeat("L.csproj", 50_001));
        WriteItems($"<Big Include=\"{entries}\" />\n<ProjectReference Include=\"@(Big)\" />");

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldContain(finding => finding.Reason.Contains("50000", StringComparison.Ordinal));
    }

    [Fact]
    public void Limits_AreTheEntryCapOfFiftyThousand()
    {
        // The entry cap is pinned by its literal value, so that a change to the constant is a change to the test as well.
        NamedItemLists.MaxEntries.ShouldBe(50_000);
    }

    private void WriteItems(string items)
    {
        solution.WriteText(Project, SdkProject("<ItemGroup>\n" + items + "\n</ItemGroup>"));
    }

    private static List<string> Sorted(ProjectReferences references)
    {
        return DimensionReads.Sorted(references);
    }

    [Fact]
    public void ListWildcard_WithMoreRemovalsThanTheExcludeCap_KeepsTheRestFollowedAndIsReported()
    {
        // Hostile: the removals that come before L2's fill the excludes of the wildcard entry to the cap, so the removal of L2 is not
        // applied: L2 stays followed, and the finding names the cap. Without the cap, L2 would be excluded.
        string filler = string.Concat(Enumerable.Range(1, 256)
            .Select(index => $"<Libs Remove=\"../other{index}/x.csproj\" />\n"));
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" />
            {filler}<Libs Remove="../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldContain(finding => finding.Reason.Contains("256", StringComparison.Ordinal));
    }

    [Fact]
    public void ListRemovals_SpendingTheComparisonBudget_LeaveTheRestUndoneAndTheListFollowed()
    {
        // Hostile: 1,000 removals of a 1,000-entry list spend the whole budget of 1,000,000 comparisons; the next removal, of L1, is
        // not applied, so every entry stays followed (uncertain) and the finding names the budget. Without the budget, L1 would go.
        string entries = string.Concat(Enumerable.Range(1, 1000).Select(index => $"<Libs Include=\"../libs/Many{index}/Many{index}.csproj\" />\n"));
        string removals = string.Concat(Enumerable.Range(1, 1000).Select(index => $"<Libs Remove=\"../nothing{index}/x.csproj\" />\n"));
        WriteItems($"""
            {entries}{removals}<Libs Remove="../libs/Many1/Many1.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        string[] expected = [.. Enumerable.Range(1, 1000).Select(index => $"libs/Many{index}/Many{index}.csproj").Order(StringComparer.Ordinal)];
        Sorted(references).ShouldBe(expected);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldContain(finding => finding.Reason.Contains("1000000", StringComparison.Ordinal));
    }

    [Fact]
    public void ListReinclude_WithMoreExcludesThanTheCap_KeepsTheWildcardFollowedAndIsReported()
    {
        // Hostile: a re-include copies its Exclude into each wildcard entry; past the cap the copy is not made, so L2 stays
        // followed and the finding names the cap. Without the cap, L2 would be excluded and every copy would carry 257 patterns.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" />
            <Again Include="@(Libs)" Exclude="{Fillers(256)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Again)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 256);
    }

    [Fact]
    public void ListWildcard_WithAnExcludeOverTheCap_IsFollowedAndIsReported()
    {
        // Hostile: the Exclude of a wildcard entry is copied into the entry; past the cap it is not, so L2 stays followed.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" Exclude="{Fillers(256)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 256);
    }

    [Fact]
    public void ListWildcards_StoringMoreExcludesThanTheBudget_AreFollowedAndReported()
    {
        // Hostile: 4,000 wildcard entries with 252 excludes each would store 1,008,000 patterns; the entries past the budget keep
        // no excludes and are followed, so L2 stays, and the finding names the budget.
        string wildcards = string.Join(';', Enumerable.Repeat("../libs/**/*.csproj", 4000));
        WriteItems($"""
            <Libs Include="{wildcards}" Exclude="{Fillers(250)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 1_000_000);
    }

    [Fact]
    public void ListExclusions_ExpandingToMoreThanTheEntryCap_ExcludeNothingAndAreReported()
    {
        // Hostile: 51 wildcard entries with an exclude each expand to 1,000 files each when an Exclude reads the list, 51,000
        // paths in all; past the entry cap the Exclude is not decided, so it excludes nothing: L1 stays followed.
        for (int index = 0; index < 1000; index++)
        {
            solution.WriteText($"skip/f{index}.x", string.Empty);
        }

        string skips = string.Concat(Enumerable.Repeat("<Skip Include=\"../skip/*.x\" Exclude=\"../skip/none.x\" />\n", 51));
        WriteItems($"""
            {skips}<Skip Include="../libs/L1/L1.csproj" />
            <ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 50_000);
    }

    [Fact]
    public void ListsThatCopyAListOfExcludesIntoEachDoubling_StayBounded_AndAreReported()
    {
        // A 1.2 KB memory bomb, scaled down: E doubles to 1,024 wildcard entries, then each doubling of L
        // excludes @(E), which copied 1,024 more patterns into every entry of L (about 9 million in all; the full file reached
        // 8 GB). The cap keeps the copies out: L stays followed, the finding names the cap, and the evaluation allocates little.
        string doublingE = string.Concat(Enumerable.Repeat("<E Include=\"@(E)\" />\n", 10));
        string doublingL = string.Concat(Enumerable.Repeat("<L Include=\"@(L)\" Exclude=\"@(E)\" />\n", 10));
        WriteItems($"""
            <E Include="../nomatch/*.x" />
            {doublingE}<L Include="../libs/*/*.csproj" />
            {doublingL}<ProjectReference Include="@(L)" />
            """);

        long before = GC.GetAllocatedBytesForCurrentThread();
        ProjectReferences references = Read(solution, Project);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 256);
        allocated.ShouldBeLessThan(40L * 1024 * 1024);
    }

    [Fact]
    public void ReferenceThatIncludesAListWithAnExcludeOverTheCap_FollowsTheWildcardAndIsReported()
    {
        // Hostile: a ProjectReference that includes a list copies its own Exclude into each wildcard entry of the list; past the
        // cap the copy is not made, so L2 stays followed. Without the cap, 50,000 entries could each take 50,000 patterns.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" />
            <ProjectReference Include="@(Libs)" Exclude="{Fillers(256)};../libs/L2/L2.csproj" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 256);
    }

    [Fact]
    public void ListWildcardExclude_OfExactlyTheCapPerEntry_IsApplied()
    {
        // 256 patterns on one wildcard entry are within the cap of one entry, so the 256th pattern, the Exclude of L2, is applied.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" Exclude="{Patterns(255)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L3/L3.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void ListWildcardExclude_OnePatternOverTheCap_IsNotAppliedAndNamesTheCap()
    {
        // 257 patterns are one over the cap of one entry: the Exclude is not copied, so L2 stays followed and the finding names 256.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" Exclude="{Patterns(256)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 256);
    }

    [Fact]
    public void ListWildcardOverItsExcludeCap_IsUncertainAndDoesNotExcludeThroughAnExcludeOfTheList()
    {
        // The entry's Exclude has 257 patterns, one over the cap, so it is not copied and the entry is uncertain. An Exclude that
        // reads the list must not drop L1 through that entry.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" Exclude="{Patterns(256)};../libs/L2/L2.csproj" />
            <ProjectReference Include="../libs/L1/L1.csproj" Exclude="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj"]);
        ShouldNameTheLimit(references, 256);
    }

    [Fact]
    public void ListWildcards_StoringExactlyTheBudget_AreAllApplied()
    {
        // 4,000 wildcard entries each store 250 excludes: 1,000,000 in all, exactly the budget, so the last copy is applied and L2
        // is excluded from every entry.
        string wildcards = string.Join(';', Enumerable.Repeat("../libs/**/*.csproj", 4000));
        WriteItems($"""
            <Libs Include="{wildcards}" Exclude="{Patterns(249)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L3/L3.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void ListWildcards_OneCopyPastTheBudget_IsNotAppliedAndNamesTheBudget()
    {
        // 4,001 wildcard entries: the 4,001st copy would need 250 stores when none are left, so that entry keeps no excludes and
        // L2 is followed through it.
        string wildcards = string.Join(';', Enumerable.Repeat("../libs/**/*.csproj", 4001));
        WriteItems($"""
            <Libs Include="{wildcards}" Exclude="{Patterns(249)};../libs/L2/L2.csproj" />
            <ProjectReference Include="@(Libs)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 1_000_000);
    }

    [Fact]
    public void ListExclusions_ExpandingToExactlyTheEntryCap_AreDecidedAndExcludeL1()
    {
        // The Exclude reads 50,000 paths in all: L1 itself, 49 wildcards of 1,000 files and one of 999 files. A wildcard is read
        // only when it has an Exclude of its own, so the Exclude gives each one an excluded pattern that matches nothing. That is the
        // cap, not past it, so the Exclude is decided and drops L1.
        WriteSkipFiles("skip", 1000);
        WriteSkipFiles("skip999", 999);
        string wildcards = string.Concat(Enumerable.Repeat("<Skip Include=\"../skip/*.x\" Exclude=\"../skip/none.x\" />\n", 49));
        WriteItems($"""
            <Skip Include="../libs/L1/L1.csproj" />
            {wildcards}<Skip Include="../skip999/*.x" Exclude="../skip/none.x" />
            <ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Where(finding => finding.Reason.Contains("50000", StringComparison.Ordinal)).ShouldBeEmpty();
    }

    [Fact]
    public void ListExclusions_ExpandingToOneOverTheEntryCap_AreNotDecidedAndNameTheCap()
    {
        // The Exclude reads 50,001 paths: L1 and 50 wildcards of 1,000 files, each with an Exclude of its own so that it is read. The
        // 50th wildcard passes the cap, so nothing is excluded.
        WriteSkipFiles("skip", 1000);
        string wildcards = string.Concat(Enumerable.Repeat("<Skip Include=\"../skip/*.x\" Exclude=\"../skip/none.x\" />\n", 50));
        WriteItems($"""
            <Skip Include="../libs/L1/L1.csproj" />
            {wildcards}<ProjectReference Include="../libs/**/*.csproj" Exclude="@(Skip)" />
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBe(["libs/L1/L1.csproj", "libs/L2/L2.csproj", "libs/L3/L3.csproj"]);
        ShouldNameTheLimit(references, 50_000);
    }

    [Fact]
    public void Limits_AreTheExcludeAndComparisonCapsOfTheSpec()
    {
        // The caps are pinned by their literal values, so that a change to a constant is a change to the test as well.
        NamedItemLists.MaxExcludesPerEntry.ShouldBe(256);
        NamedItemLists.MaxStoredExcludes.ShouldBe(1_000_000);
        NamedItemLists.MaxComparisons.ShouldBe(1_000_000);
    }

    private void WriteSkipFiles(string folder, int count)
    {
        for (int index = 0; index < count; index++)
        {
            solution.WriteText($"{folder}/f{index}.x", string.Empty);
        }
    }

    private static string Patterns(int count)
    {
        return string.Join(';', Enumerable.Range(1, count).Select(index => $"../other{index}/x.csproj"));
    }

    [Theory]
    [InlineData("<ProjectReference Include=\"../libs/L1/L1.csproj\" Exclude=\"@(Libs)\" />")]
    [InlineData("<ProjectReference Include=\"../libs/L1/L1.csproj\" /><ProjectReference Remove=\"@(Libs)\" />")]
    public void ListWhoseIncludeIsOverTheExcludeCap_IsNotCertain_SoAReferenceThatItWouldExcludeStaysFollowed(string reference)
    {
        // The Include of Libs has 258 excludes, past the cap of 256, so its wildcard keeps no exclude and is not certain: an
        // Exclude or Remove that reads it cannot drop L1 on that doubt.
        WriteItems($"""
            <Libs Include="../libs/**/*.csproj" Exclude="{Fillers(256)};../libs/L2/L2.csproj" />
            {reference}
            """);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).Contains("libs/L1/L1.csproj", StringComparer.Ordinal).ShouldBeTrue();
    }

    private static string Fillers(int count)
    {
        return string.Join(';', Enumerable.Range(0, count + 1).Select(index => $"../other{index}/x.csproj"));
    }

    private static void ShouldNameTheLimit(ProjectReferences references, int limit)
    {
        string text = limit.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct)
            .ShouldContain(finding => finding.Reason.Contains(text, StringComparison.Ordinal));
    }
}

using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Application.Tests.Support;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks the findings for the references that the reader finds in imported files: GEN005 for a file that is read but not
/// followed, once per file per solution; GEN006 for an import that cannot be read or walked, or a condition or construct that
/// cannot be decided; and GEN007 for a property that is used but not defined. All of them are warnings.
/// </summary>
public sealed class SolutionGraphImportFindingTests
{
    private const string SolutionPath = "/repo/src/App.slnx";
    private const string AppPath = "App/App.csproj";
    private const string OtherPath = "Other/Other.csproj";

    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Load_UnfollowedImport_ReportsGen005WarningNamingTheFileAndLine()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, UnfollowedTargets(line: 7)));

        Load().Findings.ShouldBeFinding(
            "GEN005",
            Severity.Warning,
            "Directory.Build.targets",
            "has 2 ProjectReference element(s) outside a Target",
            "line 7");
    }

    [Fact]
    public void Load_SameImportedFileInTwoProjects_ReportsItOnce()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithUnresolved(AppPath, UnfollowedTargets(line: 7))
            .WithUnresolved(OtherPath, UnfollowedTargets(line: 7)));

        var gen005 = ResultAssertions.WithId(Load().Findings, "GEN005").ToList();
        gen005.Count.ShouldBe(1);
    }

    [Fact]
    public void Load_ImportThatCannotBeRead_ReportsGen006WarningWithItsReason()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "Missing.targets",
            Reason: "Imported file 'Missing.targets' could not be accessed: No such file",
            Kind: UnresolvedReferenceKind.ImportUnreadable)));

        Load().Findings.ShouldBeFinding(
            "GEN006",
            Severity.Warning,
            "Imported file 'Missing.targets' could not be accessed: No such file");
    }

    [Fact]
    public void Load_ImportCycle_ReportsGen006WarningNamingTheFile()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "Loop.targets",
            Reason: "closes an import cycle",
            Kind: UnresolvedReferenceKind.ImportCycle)));

        Load().Findings.ShouldBeFinding("GEN006", Severity.Warning, "Loop.targets", "import cycle");
    }

    [Fact]
    public void Load_ImportLimit_ReportsGen006WarningWithItsReason()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "Deep/Level17.targets",
            Reason: "the imports are nested deeper than 16 levels",
            Kind: UnresolvedReferenceKind.ImportLimit)));

        Load().Findings.ShouldBeFinding("GEN006", Severity.Warning, "Deep/Level17.targets", "nested deeper than 16 levels");
    }

    [Fact]
    public void Load_ConditionThatCannotBeDecided_ReportsGen006WithTheFileAndLine()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "Shared/Common.props",
            Reason: "the condition on the item group could not be decided: the function 'MSBuild::IsOSPlatform' is not supported; "
                + "its items are kept",
            Kind: UnresolvedReferenceKind.UnknownCondition,
            Line: 4)));

        Load().Findings.ShouldBeFinding("GEN006", Severity.Warning, "Shared/Common.props", "line 4", "IsOSPlatform");
    }

    [Fact]
    public void Load_UnsupportedConstruct_ReportsGen006NotGen002()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "Shared/Common.targets",
            Reason: "a ProjectReference has no Include attribute; it is not followed",
            Kind: UnresolvedReferenceKind.UnsupportedConstruct,
            Line: 9)));

        IReadOnlyList<Finding> findings = Load().Findings;
        ResultAssertions.WithId(findings, "GEN002").ShouldBeEmpty();
        findings.ShouldBeFinding("GEN006", Severity.Warning, "Shared/Common.targets", "line 9", "no Include attribute");
    }

    [Fact]
    public void Load_UndefinedProperty_ReportsGen007NamingTheProperty()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, new UnresolvedReference(
            Include: "RepoRoot",
            Reason: "first used in 'App/App.csproj' (line 3)",
            Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
            Line: 3)));

        Load().Findings.ShouldBeFinding("GEN007", Severity.Warning, "RepoRoot", "counts as empty", "App/App.csproj");
    }

    [Fact]
    public void Load_UndefinedPropertyUsedInTwoProjects_ReportsItOnce()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithUnresolved(AppPath, new UnresolvedReference(
                Include: "RepoRoot",
                Reason: "first used in 'App/App.csproj' (line 3)",
                Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
                Line: 3))
            .WithUnresolved(OtherPath, new UnresolvedReference(
                Include: "RepoRoot",
                Reason: "first used in 'Other/Other.csproj' (line 5)",
                Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
                Line: 5)));

        ResultAssertions.WithId(Load().Findings, "GEN007").Count.ShouldBe(1);
    }

    [Fact]
    public void Load_ManyUndefinedProperties_ReportsOneGen007WithTheCountFirstTenAndAllDetails()
    {
        string[] names = [.. Enumerable.Range(1, 12).Select(index => $"Prop{index:D2}")];
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, UndefinedNames(names)));
        var gen007 = ResultAssertions.WithId(Load().Findings, "GEN007").ToList();
        gen007.Count.ShouldBe(1);
        gen007[0].Message.ShouldContain("12 properties are not defined");
        gen007[0].Message.ShouldContain(
            "Prop01, Prop02, Prop03, Prop04, Prop05, Prop06, Prop07, Prop08, Prop09, Prop10, and 2 more");
        gen007[0].Details.ShouldNotBeNull();
        gen007[0].Details!.Count.ShouldBe(12);
        gen007[0].Details![0].ShouldStartWith("Prop01:");
    }

    [Fact]
    public void Load_SeveralUndecidedConstructsInOneFile_ReportsOneGen006WithTheCountAndFirstLine()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath).WithUnresolved(AppPath, [
            Undecided(line: 12, reason: "the condition on the item group could not be decided: the function 'MSBuild::IsOSPlatform' is not supported"),
            Undecided(line: 4, reason: "the condition on the group could not be decided: the function 'MSBuild::MakeRelative' is not supported"),
            Undecided(line: 9, reason: "a ProjectReference has no Include attribute; it is not followed"),
        ]));
        var gen006 = ResultAssertions.WithId(Load().Findings, "GEN006").ToList();
        gen006.Count.ShouldBe(1);
        gen006[0].Message.ShouldContain("Shared/Common.props");
        gen006[0].Message.ShouldContain("3 constructs could not be decided");
        gen006[0].Message.ShouldContain("the first at line 4");
        gen006[0].Details.ShouldNotBeNull();
        gen006[0].Details!.Count.ShouldBe(3);
        gen006[0].Details![0].ShouldStartWith("line 4:");
    }

    [Fact]
    public void Load_SameUndecidedConditionInTwoProjects_CountsOnceWithTheSingleMessage()
    {
        bench.Solutions.Add(new SolutionFixture(SolutionPath)
            .WithUnresolved(AppPath, [Undecided(line: 4, reason: "the condition on the group could not be decided: the function 'MSBuild::IsOSPlatform' is not supported")])
            .WithUnresolved(OtherPath, [Undecided(line: 4, reason: "the condition on the group could not be decided: the function 'MSBuild::IsOSPlatform' is not supported")]));
        var gen006 = ResultAssertions.WithId(Load().Findings, "GEN006").ToList();
        gen006.Count.ShouldBe(1);
        gen006[0].Message.ShouldContain("line 4");
        gen006[0].Message.ShouldContain("IsOSPlatform");
        gen006[0].Details.ShouldBeNull();
    }

    private static UnresolvedReference[] UndefinedNames(IEnumerable<string> names)
    {
        return [.. names.Select(name => new UnresolvedReference(
            Include: name,
            Reason: "first used in 'App/App.csproj' (line 3)",
            Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty,
            Line: 3))];
    }

    private static UnresolvedReference Undecided(int line, string reason)
    {
        return new UnresolvedReference(
            Include: "Shared/Common.props",
            Reason: reason,
            Kind: UnresolvedReferenceKind.UnknownCondition,
            Line: line);
    }

    private static UnresolvedReference[] UnfollowedTargets(int line)
    {
        return
        [
            new UnresolvedReference(
                Include: "Directory.Build.targets",
                Reason: "has 2 ProjectReference element(s) outside a Target",
                Kind: UnresolvedReferenceKind.UnfollowedImportReference,
                Line: line),
        ];
    }

    private SolutionGraphSet Load()
    {
        return ResultAssertions.ValueOf(SolutionGraphLoading.Load(bench, 1, CancellationToken.None, SolutionPath));
    }
}

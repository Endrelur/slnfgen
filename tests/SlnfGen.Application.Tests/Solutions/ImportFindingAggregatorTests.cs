using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks how the import warnings are summed up: each undefined property is named once with its first reason, the names are
/// listed up to ten with the rest counted, and a construct that is reported twice is shown once.
/// </summary>
public sealed class ImportFindingAggregatorTests
{
    private static readonly ProjectPath Source = ProjectPath.From("src/A/A.csproj");

    private const int NamesShown = 10;

    [Fact]
    public void UndefinedProperty_ShowsTheReasonOfItsFirstUse()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        aggregator.Add(Undefined("Flag", "first use at line 3"), Source);
        aggregator.Add(Undefined("Flag", "second use at line 9"), Source);
        aggregator.Add(Undefined("Other", "only use"), Source);

        List<Finding> findings = Findings(aggregator);

        findings.Count.ShouldBe(1);
        findings[0].Details!.Any(detail => string.Equals(detail, "Flag: first use at line 3", StringComparison.Ordinal)).ShouldBeTrue();
        findings[0].Details!.Any(detail => detail.Contains("second use", StringComparison.Ordinal)).ShouldBeFalse();
    }

    [Fact]
    public void UndefinedProperties_ExactlyTen_AreAllNamedWithoutAnyCount()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        for (int index = 1; index <= NamesShown; index++)
        {
            aggregator.Add(Undefined($"P{index:D2}", "used"), Source);
        }

        Findings(aggregator).Single().Message.ShouldBe(
            "10 properties are not defined, so they count as empty: P01, P02, P03, P04, P05, P06, P07, P08, P09, P10.");
    }

    [Fact]
    public void UndefinedProperties_ElevenNames_CountTheOneNotShown()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        for (int index = 1; index <= NamesShown + 1; index++)
        {
            aggregator.Add(Undefined($"P{index:D2}", "used"), Source);
        }

        Findings(aggregator).Single().Message.ShouldEndWith(", and 1 more.");
    }

    [Fact]
    public void UndecidedConstruct_ReportedTwice_IsShownOnce()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        UnresolvedReference construct = Undecided("App/A.csproj", line: 4, "the condition could not be decided");
        aggregator.Add(construct, Source);
        aggregator.Add(construct, Source);

        List<Finding> findings = Findings(aggregator);

        findings.Count.ShouldBe(1);
        findings[0].Message.ShouldNotContain("constructs could not be decided");
    }

    [Fact]
    public void UndecidedConstructs_OfOneFile_AreCountedAndOrderedByLine()
    {
        var aggregator = new ImportFindingAggregator(collectEvidence: true);
        aggregator.Add(Undecided("App/A.csproj", line: 9, "second"), Source);
        aggregator.Add(Undecided("App/A.csproj", line: 4, "first"), Source);

        Findings(aggregator).Single().Message.ShouldContain("2 constructs could not be decided, the first at line 4");
    }

    private static UnresolvedReference Undefined(string name, string reason)
    {
        return new UnresolvedReference(
            Include: name,
            Reason: reason,
            Kind: UnresolvedReferenceKind.UndefinedPropertyEmpty);
    }

    private static UnresolvedReference Undecided(string file, int line, string reason)
    {
        return new UnresolvedReference(
            Include: file,
            Reason: reason,
            Kind: UnresolvedReferenceKind.UnknownCondition,
            Line: line);
    }

    private static List<Finding> Findings(ImportFindingAggregator aggregator)
    {
        var findings = new List<Finding>();
        aggregator.AddFindings(findings);
        return findings;
    }
}

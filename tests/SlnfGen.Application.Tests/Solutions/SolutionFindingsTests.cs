using Shouldly;
using SlnfGen.Application.Solutions;
using SlnfGen.Domain.Findings;
using SlnfGen.Domain.Projects;
using Xunit;

namespace SlnfGen.Application.Tests.Solutions;

/// <summary>
/// Checks the wording of the GEN002 finding: that it names the line of the reference when the line is known, and that
/// a conditioned reference is described as kept rather than skipped.
/// </summary>
public sealed class SolutionFindingsTests
{
    private static readonly ProjectPath Project = ProjectPath.From("App/App.csproj");

    [Fact]
    public void UnresolvedReferenceIn_WithALine_NamesTheLineInTheMessage()
    {
        UnresolvedReference reference = new(
            Include: "Lib\\Lib.csproj",
            Reason: "property 'Foo' is not defined",
            Kind: UnresolvedReferenceKind.UndefinedProperty,
            Line: 4);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Message.ShouldContain("Reference 'Lib\\Lib.csproj' in ");
        finding.Message.ShouldContain("(line 4) is not resolved: property 'Foo' is not defined");
    }

    [Fact]
    public void UnresolvedReferenceIn_WithoutALine_OmitsTheLine()
    {
        UnresolvedReference reference = new(
            Include: "Lib\\Lib.csproj",
            Reason: "wildcards are not expanded",
            Kind: UnresolvedReferenceKind.Wildcard);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Message.ShouldNotContain("(line");
    }

    [Fact]
    public void UnresolvedReferenceIn_Condition_HintSaysTheReferenceIsKept()
    {
        UnresolvedReference reference = new(
            Include: "Lib\\Lib.csproj",
            Reason: "the Condition attribute is not evaluated",
            Kind: UnresolvedReferenceKind.Condition,
            Line: 3);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Hint.ShouldBe(
            "Kept: the condition is not evaluated, so the reference counts even if the condition is false.");
    }

    [Fact]
    public void UnresolvedReferenceIn_Condition_MessageSaysTheReferenceIsKeptAndDoesNotSayNotResolved()
    {
        UnresolvedReference reference = new(
            Include: "Lib\\Lib.csproj",
            Reason: "has a Condition that is not evaluated",
            Kind: UnresolvedReferenceKind.Condition,
            Line: 3);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Message.ShouldBe(
            "Reference 'Lib\\Lib.csproj' in 'App/App.csproj' (line 3) has a Condition that is not evaluated; the reference is kept.");
        finding.Message.ShouldNotContain("not resolved");
    }

    [Fact]
    public void UnresolvedReferenceIn_LongReferenceText_MessageShowsNoMoreThanTheEchoLimit()
    {
        string longText = new('a', ReferenceText.MaxEchoLength + 1);
        UnresolvedReference reference = new(
            Include: longText,
            Reason: "the reference is longer than 4096 characters after property expansion",
            Kind: UnresolvedReferenceKind.TooLong,
            Line: 3);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Message.ShouldNotContain(longText);
    }

    [Fact]
    public void ReferenceOutsideSolution_LongProjectPath_MessageShowsNoMoreThanTheEchoLimit()
    {
        string longPath = new string('p', ReferenceText.MaxEchoLength + 1) + "/App.csproj";

        Finding finding = SolutionFindings.ReferenceOutsideSolution(ProjectPath.From(longPath), ProjectPath.From("Lib/Lib.csproj"));

        finding.Message.ShouldNotContain(new string('p', ReferenceText.MaxEchoLength + 1));
    }

    [Fact]
    public void UnresolvedReferenceIn_UndefinedProperty_HintStillSaysGenerationSkippedTheReference()
    {
        UnresolvedReference reference = new(
            Include: "$(Foo)\\Lib.csproj",
            Reason: "property 'Foo' is not defined",
            Kind: UnresolvedReferenceKind.UndefinedProperty,
            Line: 3);

        Finding finding = SolutionFindings.UnresolvedReferenceIn(Project, reference);

        finding.Hint.ShouldNotBeNull().ShouldContain("Generation skipped this reference");
    }

    [Fact]
    public void OperatingSystemEdgeIn_IsGen010Information_AndNamesTheEdgeAndItsSystems()
    {
        // Scenario 21: the information names the edge, the project that holds it, the systems that add it and the configuration key.
        UnresolvedReference reference = new(
            Include: "Unix/Unix.csproj",
            Reason: "exists only under linux, osx",
            Kind: UnresolvedReferenceKind.OperatingSystemEdge);

        Finding finding = SolutionFindings.OperatingSystemEdgeIn(Project, reference, ["linux", "osx"]);

        finding.Id.ShouldBe("GEN010");
        finding.Severity.ShouldBe(Severity.Info);
        finding.Message.ShouldContain("Reference 'Unix/Unix.csproj' in 'App/App.csproj' is kept: it exists only under linux, osx");
        finding.Hint.ShouldNotBeNull().ShouldContain("operatingSystems");
        finding.Evidence.ShouldNotBeNull().Single().Dimension.ShouldNotBeNull().Name.ShouldBe("operatingSystem");
    }
}

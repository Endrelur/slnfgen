using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the facts that the evaluation keeps for the evidence of a finding (accuracy-gaps T4, scenarios 43 to 45): every site that
/// reads an undefined property, the function of an undecided condition with the edge that it keeps, and the systems of an
/// operating-system edge. The facts are not findings, so they are read from ProjectReferences.Facts.
/// </summary>
public sealed class EvidenceFactTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void UndefinedProperty_IsRecordedAtEachSiteThatReadsIt()
    {
        // Each condition reads Missing once: three sites, not the first read only.
        WriteProject(string.Concat(Enumerable.Range(1, 3).Select(index =>
            $"<ItemGroup Condition=\"'$(Missing)' == 'x{index}'\"><ProjectReference Include=\"K{index}.csproj\" /></ItemGroup>\n")));

        ProjectReferences references = ReadWithEvidence(solution, ProjectPath);

        ReferenceFact[] sites = Facts(references, UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Where(fact => fact.Names.Contains("Missing", StringComparer.Ordinal))
            .ToArray();
        sites.Length.ShouldBe(3);
        sites.Select(fact => fact.Line).Distinct().Count().ShouldBe(3);
        sites.All(fact => string.Equals(fact.File, ProjectPath, StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public void LeanRead_KeepsNoFactsAndTheSameFindings()
    {
        // A run whose report is not JSON does not collect evidence: the findings and the edges are those of a run that does.
        WriteProject("<ItemGroup Condition=\"'$(Missing)' == 'x' Or $([MSBuild]::Unsupported('x'))\"><ProjectReference Include=\"Kept.csproj\" /></ItemGroup>\n");

        ProjectReferences lean = Read(solution, ProjectPath);
        ProjectReferences collected = ReadWithEvidence(solution, ProjectPath);

        (lean.Facts ?? []).ShouldBeEmpty();
        (collected.Facts ?? []).ShouldNotBeEmpty();
        lean.Unresolved.ShouldBe(collected.Unresolved);
        Edges(lean).ShouldBe(Edges(collected));
    }

    [Fact]
    public void UndecidedCondition_KeepsItsEdgeWithItsFunctionAndTarget()
    {
        WriteProject("<ItemGroup Condition=\"$([MSBuild]::Unsupported('x'))\"><ProjectReference Include=\"Kept.csproj\" /></ItemGroup>\n");

        ProjectReferences references = ReadWithEvidence(solution, ProjectPath);

        ReferenceFact[] facts = Facts(references, UnresolvedReferenceKind.UnknownCondition).ToArray();
        facts.ShouldAllBe(fact => string.Equals(fact.File, ProjectPath, StringComparison.Ordinal));
        facts.Any(fact => string.Equals(fact.Function, "MSBuild::Unsupported", StringComparison.Ordinal)).ShouldBeTrue();
        facts.Single(fact => fact.Target is not null).Target.ShouldBe("src/A/Kept.csproj");
    }

    [Fact]
    public void OperatingSystemEdge_CarriesTheSystemsThatAddIt()
    {
        WriteProject("<ProjectReference Include=\"Win.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('windows'))\" />\n");

        ProjectReferences references = ReadWithEvidence(solution, ProjectPath);

        ReferenceFact edge = (references.Facts ?? []).Single(fact => fact.Construct == UnresolvedReferenceKind.OperatingSystemEdge);
        edge.Target.ShouldBe("src/A/Win.csproj");
        edge.DimensionName.ShouldBe("operatingSystem");
        edge.DimensionValues.ShouldBe(["windows"]);
    }

    private static IEnumerable<ReferenceFact> Facts(ProjectReferences references, UnresolvedReferenceKind construct)
    {
        return (references.Facts ?? []).Where(fact => fact.Construct == construct);
    }

    private void WriteProject(string body)
    {
        solution.WriteText(ProjectPath, $"<Project Sdk=\"Microsoft.NET.Sdk\">\n{body}</Project>\n");
    }
}

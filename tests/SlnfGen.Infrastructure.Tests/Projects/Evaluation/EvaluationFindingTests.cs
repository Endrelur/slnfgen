using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the findings of the evaluator against the switch: a followed import is not reported as GEN005, and with the switch
/// off the 0.1.x graph and GEN005 are produced.
/// </summary>
public sealed class EvaluationFindingTests : IDisposable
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
    public void FollowedImport_IsNotReportedAsGen005()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("<ItemGroup><ProjectReference Include=\"Far.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Far.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnfollowedImportReference).ShouldBeEmpty();
    }

    [Fact]
    public void FollowImportsFalse_ReportsGen005AndAddsNoEdge()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("<ItemGroup><ProjectReference Include=\"Far.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, ProjectPath, followImports: false));

        Edges(references).ShouldBeEmpty();
        ImportFindings.Unfollowed(references).Count.ShouldBe(1);
    }

    [Fact]
    public void UnknownCondition_ReportsTheLineOfTheReference()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup>
              <ProjectReference Include="Kept.csproj" Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))" />
            </ItemGroup>
            """));

        Findings(Read(solution, ProjectPath), UnresolvedReferenceKind.UnknownCondition).Single().Line.ShouldBe(3);
    }
}

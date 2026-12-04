using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks how ProjectReference items are added and removed: lists, Remove, metadata, Target bodies and the cases the evaluator
/// cannot decide.
/// </summary>
public sealed class ItemEvaluationTests : IDisposable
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
    public void SemicolonList_AddsEachTarget()
    {
        WriteItems("<ProjectReference Include=\"A.csproj;B.csproj\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/A.csproj", "src/A/B.csproj"]);
    }

    [Fact]
    public void Remove_RemovesAnEarlierIncludeOfTheSamePath()
    {
        WriteItems("""
            <ProjectReference Include="A.csproj" />
            <ProjectReference Include="B.csproj" />
            <ProjectReference Remove="A.csproj" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/B.csproj"]);
    }

    [Fact]
    public void Remove_OfAnItemThatComesLater_DoesNotRemoveIt()
    {
        WriteItems("""
            <ProjectReference Remove="A.csproj" />
            <ProjectReference Include="A.csproj" />
            """);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/A.csproj"]);
    }

    [Fact]
    public void Remove_WithAnUnknownCondition_DoesNotRemoveAndIsReported()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="A.csproj" /></ItemGroup>
            <ItemGroup Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))"><ProjectReference Remove="A.csproj" /></ItemGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/A.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldNotBeEmpty();
    }

    [Fact]
    public void Remove_WithAnItemTransform_DoesNotRemoveAndIsReported()
    {
        WriteItems("""
            <ProjectReference Include="A.csproj" />
            <ProjectReference Remove="@(Other)" />
            """);

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/A.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Count.ShouldBe(1);
    }

    [Fact]
    public void Metadata_NeverDropsAnEdge()
    {
        WriteItems("""<ProjectReference Include="A.csproj" ReferenceOutputAssembly="false" OutputItemType="Plugin" PrivateAssets="all" Private="false" />""");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/A.csproj"]);
    }

    [Fact]
    public void TargetBody_ReferenceIsNotAnEdgeAndIsNotReported()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            <ItemGroup><ProjectReference Include="Lib.csproj" /></ItemGroup>
            <Target Name="Extra">
              <ItemGroup><ProjectReference Include="Build.csproj" /></ItemGroup>
            </Target>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Lib.csproj"]);
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void ItemTransformInInclude_HasNoEdgeAndIsReported()
    {
        // A whole list that no item declares is empty, as in MSBuild (scenario 91); a transform is never evaluated.
        WriteItems("<ProjectReference Include=\"@(Other->'%(FullPath)')\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Count.ShouldBe(1);
    }

    [Fact]
    public void UpdateOnly_AddsNoEdgeAndNoFinding()
    {
        WriteItems("<ProjectReference Update=\"Lib.csproj\" Private=\"false\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        references.Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty).ShouldBeEmpty();
    }

    [Fact]
    public void IncludeInADirectoryBuildTargets_IsRelativeToTheProjectNotTheFile()
    {
        solution.WriteText("src/Directory.Build.targets", PlainFile("<ItemGroup><ProjectReference Include=\"Lib/Lib.csproj\" /></ItemGroup>"));
        WriteItems(string.Empty);

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Lib/Lib.csproj"]);
    }

    private void WriteItems(string items)
    {
        solution.WriteText(ProjectPath, SdkProject("<ItemGroup>\n" + items + "\n</ItemGroup>"));
    }
}

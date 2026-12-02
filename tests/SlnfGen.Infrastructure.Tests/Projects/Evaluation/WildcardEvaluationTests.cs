using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that a wildcard ProjectReference in a project file or in an imported file is expanded against the disk, from the
/// project folder, with its Exclude applied, and that a wildcard matching nothing is reported as information.
/// </summary>
public sealed class WildcardEvaluationTests : IDisposable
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
    public void ProjectWildcard_ExpandsAgainstTheProjectFolder_InOrder()
    {
        solution.WriteText("src/A/Libs/b/B.csproj", string.Empty);
        solution.WriteText("src/A/Libs/A.csproj", string.Empty);
        WriteItems("<ProjectReference Include=\"Libs\\**\\*.csproj\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Libs/A.csproj", "src/A/Libs/b/B.csproj"]);
    }

    [Fact]
    public void ProjectWildcard_ExcludeNamesAnItemListDefinedEarlier()
    {
        solution.WriteText("src/A/Libs/Core/Core.csproj", string.Empty);
        solution.WriteText("src/A/Libs/samples/Demo/Demo.csproj", string.Empty);
        WriteItems(
            "<_Exclude Include=\"Libs\\samples\\**\\*.csproj\" />"
            + "<ProjectReference Include=\"Libs\\**\\*.csproj\" Exclude=\"@(_Exclude)\" />");

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Libs/Core/Core.csproj"]);
    }

    [Fact]
    public void ProjectWildcard_MatchesOutsideTheSolution_AreNotEdges()
    {
        solution.WriteText("src/A/Libs/A.csproj", string.Empty);
        solution.WriteText("src/A/Libs/B.csproj", string.Empty);
        WriteItems("<ProjectReference Include=\"Libs\\*.csproj\" />");
        IReadOnlySet<SlnfGen.Domain.Projects.ProjectPath> inSolution =
            new HashSet<SlnfGen.Domain.Projects.ProjectPath> { SlnfGen.Domain.Projects.ProjectPath.From("src/A/Libs/B.csproj") };

        ProjectReferences references = ResultAssertions.ValueOf(
            ProjectReads.Read(solution, ProjectPath, followImports: true, solutionProjects: inSolution));

        Edges(references).ShouldBeSamePathsAs(["src/A/Libs/B.csproj"]);
    }

    [Fact]
    public void ImportedWildcard_ExpandsAgainstTheProjectFolderNotTheImportingFolder()
    {
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Shared\\*.csproj")));
        solution.WriteText("src/A/Shared/S.csproj", string.Empty);
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup />"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Shared/S.csproj"]);
    }

    [Fact]
    public void ImportedWildcard_WithMSBuildThisFileDirectory_ExpandsAgainstTheImportingFolder()
    {
        solution.WriteText(
            "Directory.Build.targets",
            ProjectXml.PlainDocument(ProjectXml.Reference("$(MSBuildThisFileDirectory)Shared\\*.csproj")));
        solution.WriteText("Shared/S.csproj", string.Empty);
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup />"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Shared/S.csproj"]);
    }

    [Fact]
    public void ItemGroupWithoutReferences_WithAnUndecidedCondition_IsNotReported()
    {
        WriteItems(
            "<ItemGroup Condition=\"$(Undecided.Contains('x'))\"><PackageReference Include=\"Lib\" /></ItemGroup>"
            + "<ProjectReference Include=\"Other.csproj\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Other.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldBeEmpty();
    }

    [Fact]
    public void Wildcard_MatchingNothing_IsReportedAsNoMatchAndAddsNoProject()
    {
        WriteItems("<ProjectReference Include=\"Missing\\*.csproj\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.WildcardNoMatch).Count.ShouldBe(1);
    }

    private void WriteItems(string items)
    {
        solution.WriteText(ProjectPath, SdkProject("<ItemGroup>\n" + items + "\n</ItemGroup>"));
    }
}

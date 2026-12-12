using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the imports that the evaluator follows: the Directory.Build files, switched off by a property or by config, the
/// explicit imports of a project and of an imported file, the import conditions, and the imports that cannot be read.
/// </summary>
public sealed class ImportEvaluationTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";
    private const string ProjectDirectoryBuildProps = "Directory.Build.props";
    private const string ProjectDirectoryBuildTargets = "Directory.Build.targets";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void DirectoryBuildProps_IsImportedBeforeTheBody()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Props.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Props.csproj"]);
    }

    [Fact]
    public void ImportDirectoryBuildProps_FalseInConfig_SkipsTheFile()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Props.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath, Properties(("ImportDirectoryBuildProps", "false")))).ShouldBeEmpty();
    }

    [Fact]
    public void ImportDirectoryBuildProps_SetInTheBody_IsTooLateToSkipTheProps()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Props.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup><ImportDirectoryBuildProps>false</ImportDirectoryBuildProps></PropertyGroup>"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Props.csproj"]);
    }

    [Fact]
    public void ImportDirectoryBuildTargets_SetInTheBody_SkipsTheTargetsFile()
    {
        solution.WriteText(ProjectDirectoryBuildTargets, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Targets.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup><ImportDirectoryBuildTargets>false</ImportDirectoryBuildTargets></PropertyGroup>"));

        Edges(Read(solution, ProjectPath)).ShouldBeEmpty();
    }

    [Fact]
    public void DirectoryBuildTargetsPath_SetInTheBody_UsesThatFileInsteadOfTheNearest()
    {
        solution.WriteText(ProjectDirectoryBuildTargets, PlainFile("<ItemGroup><ProjectReference Include=\"Root.csproj\" /></ItemGroup>"));
        solution.WriteText("src/A/Custom/My.targets", PlainFile("<ItemGroup><ProjectReference Include=\"Mine.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><DirectoryBuildTargetsPath>$(MSBuildProjectDirectory)/Custom/My.targets</DirectoryBuildTargetsPath></PropertyGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Mine.csproj"]);
    }

    [Fact]
    public void ExplicitLiteralImport_IsFollowed()
    {
        solution.WriteText("src/A/Shared.props", PlainFile("<ItemGroup><ProjectReference Include=\"Shared.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"Shared.props\" />"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Shared.csproj"]);
    }

    [Fact]
    public void ImportWithMSBuildThisFileDirectory_IsRelativeToTheImportingFile()
    {
        solution.WriteText(ProjectDirectoryBuildTargets, PlainFile("<Import Project=\"$(MSBuildThisFileDirectory)Shared/Shared.targets\" />"));
        solution.WriteText("Shared/Shared.targets", PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Deep.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Shared/Deep.csproj"]);
    }

    [Fact]
    public void ParentDirectoryBuildProps_IsReachedThroughGetPathOfFileAbove()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Root.csproj\" /></ItemGroup>"));
        solution.WriteText("src/Directory.Build.props", PlainFile("""
            <Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />
            """));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Root.csproj"]);
    }

    [Fact]
    public void SdkLessProject_WithoutCommonImport_IsNotGivenDirectoryBuildFiles()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Props.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, PlainFile(string.Empty));

        Edges(Read(solution, ProjectPath)).ShouldBeEmpty();
    }

    [Fact]
    public void SdkLessProject_ImportingCommonProps_IsGivenDirectoryBuildProps()
    {
        solution.WriteText(ProjectDirectoryBuildProps, PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)Props.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, PlainFile("<Import Project=\"$(MSBuildToolsPath)\\Microsoft.Common.props\" />"));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["Props.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void MissingPlainImport_IsReportedAsUnreadable()
    {
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"Missing.props\" />"));

        Findings(Read(solution, ProjectPath), UnresolvedReferenceKind.ImportUnreadable).Count.ShouldBe(1);
    }

    [Fact]
    public void ConditionalImport_WithFalseCondition_IsNotReadAndNotReported()
    {
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"Missing.props\" Condition=\"Exists('Missing.props')\" />"));

        Read(solution, ProjectPath).Unresolved.Where(reference => reference.Kind != UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .ShouldBeEmpty();
    }

    [Fact]
    public void ImportWithUnknownCondition_IsFollowedAndReported()
    {
        solution.WriteText("src/A/Shared.props", PlainFile("<ItemGroup><ProjectReference Include=\"Shared.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"Shared.props\" Condition=\"$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))\" />"));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Shared.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldNotBeEmpty();
    }

    [Fact]
    public void ImportCycleOnTheSlice_StopsAtTheRepeatAndWarnsOnce()
    {
        solution.WriteText("src/A/First.props", PlainFile("<Import Project=\"Second.props\" />"));
        solution.WriteText(
            "src/A/Second.props",
            PlainFile("<Import Project=\"First.props\" /><ItemGroup><ProjectReference Include=\"../B/B.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"First.props\" />"));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).Count.ShouldBe(1);
        Findings(references, UnresolvedReferenceKind.ImportCycle).Count.ShouldBe(1);
    }

    [Fact]
    public void ImportCycleOffTheSlice_IsNotWalkedAndNotReported()
    {
        solution.WriteText("src/A/First.props", PlainFile("<Import Project=\"Second.props\" />"));
        solution.WriteText("src/A/Second.props", PlainFile("<Import Project=\"First.props\" />"));
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"First.props\" />"));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.ImportCycle).ShouldBeEmpty();
    }

    [Fact]
    public void SdkImport_IsNotReadAndIsNotAWarning()
    {
        solution.WriteText(ProjectPath, PlainFile("<Import Project=\"Sdk.props\" Sdk=\"Microsoft.NET.Sdk\" />"));

        Findings(Read(solution, ProjectPath), UnresolvedReferenceKind.ImportUnreadable).ShouldBeEmpty();
    }

    [Fact]
    public void ImportPathWithUnsupportedFunction_IsNotReadAndIsReported()
    {
        solution.WriteText(ProjectPath, SdkProject("<Import Project=\"$([System.IO.File]::Foo())\" />"));

        Findings(Read(solution, ProjectPath), UnresolvedReferenceKind.ImportUndecided).Count.ShouldBe(1);
    }
}

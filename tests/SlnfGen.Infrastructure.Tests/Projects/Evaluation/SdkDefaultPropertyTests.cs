using Shouldly;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.DimensionReads;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the SDK defaults that Directory.Build files use to find their parent: _DirectoryBuildPropsFile and
/// _DirectoryBuildTargetsFile (accuracy-gaps T2, G2). The shapes are the ones of orleans' test and src folders, and a file that
/// defines one of the names itself keeps its value.
/// </summary>
public sealed class SdkDefaultPropertyTests : IDisposable
{
    private const string Project = "test/A/A.csproj";
    private const string TargetsProject = "src/A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void ParentPropsReachedThroughTheSdkDefault_IsImported()
    {
        // Scenario 29, the orleans shape (test/Directory.Build.props:2-6): the parent file is named by _DirectoryBuildPropsFile.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup><SourceRoot>$(MSBuildThisFileDirectory)</SourceRoot></PropertyGroup>
            <ItemGroup Condition="'$(SourceRoot)' != ''"><ProjectReference Include="$(SourceRoot)B\B.csproj" /></ItemGroup>
            """));
        solution.WriteText("test/Directory.Build.props", PlainFile("""
            <PropertyGroup>
              <_ParentDirectoryBuildPropsPath Condition="'$(_DirectoryBuildPropsFile)' != ''">$([System.IO.Path]::Combine('..', '$(_DirectoryBuildPropsFile)'))</_ParentDirectoryBuildPropsPath>
            </PropertyGroup>
            <Import Project="$(_ParentDirectoryBuildPropsPath)" Condition="Exists('$(_ParentDirectoryBuildPropsPath)')"/>
            """));
        solution.WriteText(Project, SdkProject(string.Empty));

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void ParentTargetsReachedThroughTheSdkDefault_IsImported()
    {
        // Scenario 29 for targets, the orleans src shape (src/Directory.Build.targets:2-6).
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)C\C.csproj" /></ItemGroup>
            """));
        solution.WriteText("src/Directory.Build.targets", PlainFile("""
            <PropertyGroup>
              <_ParentDirectoryBuildTargetsPath Condition="'$(_DirectoryBuildTargetsFile)' != ''">$([System.IO.Path]::Combine('..', '$(_DirectoryBuildTargetsFile)'))</_ParentDirectoryBuildTargetsPath>
            </PropertyGroup>
            <Import Project="$(_ParentDirectoryBuildTargetsPath)" Condition="Exists('$(_ParentDirectoryBuildTargetsPath)')"/>
            """));
        solution.WriteText(TargetsProject, SdkProject(string.Empty));

        Sorted(Read(solution, TargetsProject)).ShouldBeSamePathsAs(["C/C.csproj"]);
    }

    [Fact]
    public void ParentPropsWithoutTheSdkDefault_IsNotImported()
    {
        // Scenario 29, the 0.2.0 behaviour that the defaults replace: the same chain without the names is not followed.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)B\B.csproj" /></ItemGroup>
            """));
        solution.WriteText("test/Directory.Build.props", PlainFile("""
            <PropertyGroup>
              <_ParentDirectoryBuildPropsPath Condition="'$(_DirectoryBuildPropsFile)' == 'x'">$([System.IO.Path]::Combine('..', '$(_DirectoryBuildPropsFile)'))</_ParentDirectoryBuildPropsPath>
            </PropertyGroup>
            <Import Project="$(_ParentDirectoryBuildPropsPath)" Condition="Exists('$(_ParentDirectoryBuildPropsPath)')"/>
            """));
        solution.WriteText(Project, SdkProject(string.Empty));

        Sorted(Read(solution, Project)).ShouldBeEmpty();
    }

    [Fact]
    public void PropsNameDefinedByTheFile_IsKept()
    {
        // Scenario 31 for the props name: the SDK sets _DirectoryBuildPropsFile before it imports the root Directory.Build.props, so a
        // value that test/Directory.Build.props sets stays visible to the statements after it.
        solution.WriteText("Directory.Build.props", PlainFile(string.Empty));
        solution.WriteText("test/Directory.Build.props", PlainFile("""
            <PropertyGroup><_DirectoryBuildPropsFile>Custom.props</_DirectoryBuildPropsFile></PropertyGroup>
            <ItemGroup Condition="'$(_DirectoryBuildPropsFile)' == 'Custom.props'"><ProjectReference Include="$(MSBuildThisFileDirectory)..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(_DirectoryBuildPropsFile)' == 'Directory.Build.props'"><ProjectReference Include="$(MSBuildThisFileDirectory)..\B\B.csproj" /></ItemGroup>
            """));
        solution.WriteText(Project, SdkProject(string.Empty));

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["C/C.csproj"]);
    }

    [Fact]
    public void TargetsNameDefinedBeforeTheTargetsImport_IsKept()
    {
        // Scenario 31: a file that defines _DirectoryBuildTargetsFile itself keeps its value; the SDK default is set only when the
        // name is still undefined. The project body sets Custom.targets before the Sdk.targets import, and the root targets file
        // reads it.
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(_DirectoryBuildTargetsFile)' == 'Custom.targets'"><ProjectReference Include="$(MSBuildThisFileDirectory)C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(_DirectoryBuildTargetsFile)' == 'Directory.Build.targets'"><ProjectReference Include="$(MSBuildThisFileDirectory)B\B.csproj" /></ItemGroup>
            """));
        solution.WriteText(TargetsProject, SdkProject("<PropertyGroup><_DirectoryBuildTargetsFile>Custom.targets</_DirectoryBuildTargetsFile></PropertyGroup>"));

        Sorted(Read(solution, TargetsProject)).ShouldBeSamePathsAs(["C/C.csproj"]);
    }

    [Fact]
    public void TargetsNameUnset_IsTheSdkDefault()
    {
        // Scenario 31, the other side: with no definition in the project, the name is the SDK default at the targets import.
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(_DirectoryBuildTargetsFile)' == 'Directory.Build.targets'"><ProjectReference Include="$(MSBuildThisFileDirectory)B\B.csproj" /></ItemGroup>
            """));
        solution.WriteText(TargetsProject, SdkProject(string.Empty));

        Sorted(Read(solution, TargetsProject)).ShouldBeSamePathsAs(["B/B.csproj"]);
    }
}

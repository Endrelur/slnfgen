using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the property functions that the evaluator supports, and that any other function leaves the value unknown.
/// </summary>
public sealed class FunctionEvaluationTests : IDisposable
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
    public void GetDirectoryNameOfFileAbove_FindsTheNearestFolderWithTheFile()
    {
        solution.WriteText("marker.txt", "x");
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$([MSBuild]::GetDirectoryNameOfFileAbove($(MSBuildProjectDirectory), 'marker.txt'))/Lib.csproj" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Lib.csproj"]);
    }

    [Fact]
    public void GetPathOfFileAbove_ReturnsTheFullPathOfTheNearestFile()
    {
        solution.WriteText("Lib.csproj", "<Project />");
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$([MSBuild]::GetPathOfFileAbove('Lib.csproj', '$(MSBuildProjectDirectory)'))" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Lib.csproj"]);
    }

    [Fact]
    public void NormalizePath_ResolvesParentSegments()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$([MSBuild]::NormalizePath('$(MSBuildProjectDirectory)', '..', 'Lib', 'Lib.csproj'))" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/Lib/Lib.csproj"]);
    }

    [Fact]
    public void EnsureTrailingSlash_AddsTheSeparator()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$([MSBuild]::EnsureTrailingSlash('Lib'))Lib.csproj" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Lib/Lib.csproj"]);
    }

    [Fact]
    public void UnsupportedFunction_LeavesTheValueUnknown_AddsNoEdgeAndIsReported()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup>
              <ProjectReference Include="$([System.IO.File]::ReadAllText('x.txt'))" />
              <ProjectReference Include="Kept.csproj" />
            </ItemGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Count.ShouldBe(1);
    }

    [Fact]
    public void StringFunction_EndsWithOnAProperty_IsEvaluated()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><Name>Lib</Name></PropertyGroup>
            <ItemGroup><ProjectReference Include="Ends.csproj" Condition="'$(Name.EndsWith('ib'))' == 'True'" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Ends.csproj"]);
    }

    [Theory]
    [InlineData("SlnfGen:OperatingSystems")]
    [InlineData("SlnfGen:MSBuildSdks.PackageFolder")]
    public void PropertyFunction_OnANameWithAColon_ReadsNoProperty_AndIsReported(string name)
    {
        // MSBuild rejects a property name with a colon, so a project cannot read the internal values that the tool keeps under
        // such names, not even through a function call on them.
        solution.WriteText(ProjectPath, SdkProject($$"""
            <ItemGroup><ProjectReference Include="$({{name}}.Trim())/Lib.csproj" /></ItemGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath, Properties((name, "Lib")));

        Edges(references).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).Count.ShouldBe(1);
    }
}

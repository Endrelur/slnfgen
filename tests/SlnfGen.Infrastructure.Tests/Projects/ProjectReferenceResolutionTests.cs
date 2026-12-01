using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks how a project reference is resolved to a path relative to the solution folder, including separators,
/// built-in properties, user properties and targets outside the solution folder.
/// </summary>
public sealed class ProjectReferenceResolutionTests : IDisposable
{
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData("..\\Lib\\Lib.csproj")]
    [InlineData("../Lib/Lib.csproj")]
    public void Read_RelativeIncludeWithEitherSeparator_ResolvesAgainstTheProjectFolder(string include)
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference(include)));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
    }

    [Fact]
    public void Read_ProjectInSubfolder_ReturnsPathRelativeToTheSolutionFolder()
    {
        WriteProject("src/App/App.csproj", ProjectXml.Document(ProjectXml.Reference("..\\Lib\\Lib.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "src/App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["src/Lib/Lib.csproj"]);
    }

    [Theory]
    [InlineData("$(MSBuildThisFileDirectory)..\\Lib\\Lib.csproj")]
    [InlineData("$(MSBuildProjectDirectory)/../Lib/Lib.csproj")]
    public void Read_BuiltInDirectoryProperties_ResolveToTheProjectFolder(string include)
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference(include)));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void Read_UserPropertyValue_IsUsedAsTextAndResolvesAgainstTheProjectFolder()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference("$(RepoRoot)\\Lib\\Lib.csproj")));
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase)
        {
            ["RepoRoot"] = "src"
        };

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj", properties));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["App/src/Lib/Lib.csproj"]);
    }

    [Fact]
    public void Read_UserPropertyRootedPath_IsUsedAsItIs()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference("$(RepoRoot)/Lib/Lib.csproj")));
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase)
        {
            ["RepoRoot"] = solution.FullPath
        };

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj", properties));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
    }

    [Fact]
    public void Read_UserPropertyDotValue_IsUsedAsTextAndIsNotResolvedByTheReader()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference("$(RepoRoot)/Lib/Lib.csproj")));
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase)
        {
            ["RepoRoot"] = "."
        };

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj", properties));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["App/Lib/Lib.csproj"]);
    }

    [Fact]
    public void Read_ReferenceNestedInsideOtherElements_IsFound()
    {
        WriteProject("App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <Target Name="Build">
                <ItemGroup>
                  <ProjectReference Include="..\Lib\Lib.csproj" />
                </ItemGroup>
              </Target>
            </Project>
            """);

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["Lib/Lib.csproj"]);
    }

    [Theory]
    [InlineData("..\\Lib\\Lib.vbproj")]
    [InlineData("..\\Lib\\Lib.fsproj")]
    public void Read_VisualBasicAndFSharpTargets_AreAccepted(string include)
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference(include)));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        references.Resolved.Count.ShouldBe(1);
    }

    [Fact]
    public void Read_TargetOutsideTheSolutionFolder_ResolvesWithParentSegments()
    {
        WriteProject("App/App.csproj", ProjectXml.Document(ProjectXml.Reference("..\\..\\Outside\\Outside.csproj")));

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, "App/App.csproj"));

        ProjectReads.TextOf(references.Resolved).ShouldBe(["../Outside/Outside.csproj"]);
    }

    private void WriteProject(string relativePath, string content)
    {
        solution.WriteText(relativePath, content);
    }
}

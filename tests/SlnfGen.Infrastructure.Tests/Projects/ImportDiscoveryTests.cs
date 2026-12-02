using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks which Directory.Build.props and Directory.Build.targets files MSBuild imports for a project. Only the nearest
/// file of each kind is used, and a project gets them when it is SDK-style or imports the matching Microsoft.Common file.
/// The files are seen through the references they hold, which are reported as GEN005.
/// </summary>
public sealed class ImportDiscoveryTests : IDisposable
{
    private const string SdkProject = "src/A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_SdkProject_ReportsOnlyTheNearestDirectoryBuildTargets()
    {
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Far\\Far.csproj")));
        solution.WriteText("src/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Near\\Near.csproj")));
        WriteSdkProject();

        List<UnresolvedReference> unfollowed = ImportFindings.Unfollowed(ReadSdkProject());

        unfollowed.Select(reference => reference.Include).ShouldBeSamePathsAs(["src/Directory.Build.targets"]);
    }

    [Fact]
    public void Read_SdkProject_ReportsDirectoryBuildPropsBeforeDirectoryBuildTargets()
    {
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Reference("Props\\Props.csproj")));
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Targets\\Targets.csproj")));
        WriteSdkProject();

        List<UnresolvedReference> unfollowed = ImportFindings.Unfollowed(ReadSdkProject());

        unfollowed.Select(reference => reference.Include)
            .ShouldBeSamePathsAs(["Directory.Build.props", "Directory.Build.targets"]);
    }

    [Fact]
    public void Read_SdkLessProjectWithoutAnyCommonImport_IsNotGivenTheDirectoryBuildFiles()
    {
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Reference("Props\\Props.csproj")));
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Targets\\Targets.csproj")));
        solution.WriteText(SdkProject, ProjectXml.PlainDocument());

        List<UnresolvedReference> unfollowed = ImportFindings.Unfollowed(ReadSdkProject());

        unfollowed.ShouldBeEmpty();
    }

    [Fact]
    public void Read_SdkLessProjectImportingCommonTargets_IsGivenOnlyDirectoryBuildTargets()
    {
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Reference("Props\\Props.csproj")));
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Targets\\Targets.csproj")));
        solution.WriteText(SdkProject, ProjectXml.PlainDocument(
            "  <Import Project=\"$(MSBuildToolsPath)\\Microsoft.Common.targets\" />"));

        List<UnresolvedReference> unfollowed = ImportFindings.Unfollowed(ReadSdkProject());

        unfollowed.Select(reference => reference.Include).ShouldBeSamePathsAs(["Directory.Build.targets"]);
    }

    [Fact]
    public void Read_SdkLessProjectImportingCommonProps_IsGivenOnlyDirectoryBuildProps()
    {
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Reference("Props\\Props.csproj")));
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Targets\\Targets.csproj")));
        solution.WriteText(SdkProject, ProjectXml.PlainDocument(
            "  <Import Project=\"$(MSBuildToolsPath)\\Microsoft.Common.props\" />"));

        List<UnresolvedReference> unfollowed = ImportFindings.Unfollowed(ReadSdkProject());

        unfollowed.Select(reference => reference.Include).ShouldBeSamePathsAs(["Directory.Build.props"]);
    }

    [Fact]
    public void Read_DirectoryBuildFileWithOtherCase_IsIgnoredOnLinuxAndFoundOnWindows()
    {
        solution.WriteText("directory.build.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Far\\Far.csproj")));
        WriteSdkProject();

        int expected = OperatingSystem.IsWindows() ? 1 : 0;
        ImportFindings.Unfollowed(ReadSdkProject()).Count.ShouldBe(expected);
    }

    [Fact]
    public void Read_ReferenceInsideTarget_IsNotReported()
    {
        solution.WriteText("Directory.Build.targets", """
            <Project>
              <Target Name="Build">
                <ItemGroup>
                  <ProjectReference Include="Far\Far.csproj" />
                </ItemGroup>
              </Target>
            </Project>
            """);
        WriteSdkProject();

        ImportFindings.Unfollowed(ReadSdkProject()).ShouldBeEmpty();
    }

    [Fact]
    public void Read_ConditionedReferencesInAnImportedFile_ReportTheirCountAndFirstLine()
    {
        solution.WriteText("Directory.Build.targets", """
            <Project>
              <ItemGroup Condition="'$(X)' == 'true'">
                <ProjectReference Include="Far\Far.csproj" Condition="'$(Y)' == ''" />
                <ProjectReference Include="Near\Near.csproj" />
              </ItemGroup>
            </Project>
            """);
        WriteSdkProject();

        UnresolvedReference finding = ImportFindings.Unfollowed(ReadSdkProject()).Single();

        finding.Line.ShouldBe(3);
        finding.Reason.ShouldContain("2 ProjectReference");
    }

    private void WriteSdkProject()
    {
        solution.WriteText(SdkProject, ProjectXml.Document());
    }

    private ProjectReferences ReadSdkProject()
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject));
    }
}

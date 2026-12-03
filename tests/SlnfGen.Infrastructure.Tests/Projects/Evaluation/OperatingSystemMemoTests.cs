using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that a remembered evaluation of an imported file tells the operating systems apart, also linux and osx, which share
/// the value Unix of $(OS).
/// </summary>
public sealed class OperatingSystemMemoTests : IDisposable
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
    public void MacOnlyReferenceInAnImportedFile_IsFoundUnderOsx_AlthoughLinuxHasTheSameOSValue()
    {
        solution.WriteText(
            "Directory.Build.props",
            PlainFile("<ItemGroup Condition=\"$([MSBuild]::IsOSPlatform('OSX'))\"><ProjectReference Include=\"$(MSBuildThisFileDirectory)src/Mac/Mac.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/Mac/Mac.csproj"]);
        Findings(references, UnresolvedReferenceKind.OperatingSystemEdge).Select(finding => finding.Reason).ShouldBe(["exists only under osx"]);
    }
}

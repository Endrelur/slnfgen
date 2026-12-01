using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that an imported file which cannot be read is a warning and never fails the project: a missing, malformed,
/// over-sized, non-regular or DTD-carrying file is reported as GEN006, and the run goes on.
/// </summary>
public sealed class ImportReadFailureTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const long ImportLimitBytes = 100L * 1024 * 1024;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_MissingImportedFile_ReportsUnreadableAndKeepsTheProject()
    {
        WriteDirectoryBuildTargets(ProjectXml.PlainDocument(ProjectXml.Import("Missing.targets")));
        WriteSdkProject();

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject));

        UnresolvedReference finding = ImportFindings.Unreadable(references).Single();
        finding.Include.ShouldBeSamePathAs("App/Missing.targets");
        references.Resolved.ShouldBeEmpty();
    }

    [Fact]
    public void Read_MalformedImportedFile_ReportsUnreadableWithTheXmlReason()
    {
        WriteDirectoryBuildTargets("<Project><ItemGroup></Project>");
        WriteSdkProject();

        UnresolvedReference finding = ImportFindings.Unreadable(ReadSdkProject()).Single();

        finding.Reason.ShouldContain("not valid XML");
    }

    [Fact]
    public void Read_ImportedFileWithADtd_ReportsUnreadable()
    {
        WriteDirectoryBuildTargets("<!DOCTYPE Project [ <!ENTITY name \"value\"> ]>\n<Project />");
        WriteSdkProject();

        ImportFindings.Unreadable(ReadSdkProject()).Count.ShouldBe(1);
    }

    [Fact]
    public void Read_ImportedFileLargerThanTheLimit_ReportsUnreadableNamingTheLimit()
    {
        WriteSdkProject();
        SpecialFiles.CreateSparseFile(solution.PathOf("App/Directory.Build.targets"), ImportLimitBytes + 1);

        UnresolvedReference finding = ImportFindings.Unreadable(ReadSdkProject()).Single();

        finding.Reason.ShouldContain("larger than");
    }

    [Fact]
    public void Read_ImportedNamedPipe_ReportsUnreadableWithoutBlocking()
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        WriteSdkProject();
        SpecialFiles.CreateFifo(solution.PathOf("App/Directory.Build.targets"));

        ProjectReferences references = ResultAssertions.ValueOf(FileGuardRuns.Completing(
            () => ProjectReads.Read(solution, SdkProject)));

        ImportFindings.Unreadable(references).Single().Reason.ShouldContain("not a regular file");
    }

    private void WriteDirectoryBuildTargets(string content)
    {
        solution.WriteText("App/Directory.Build.targets", content);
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

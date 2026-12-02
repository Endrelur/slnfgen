using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that an imported file which cannot be read is a warning and never fails the project: a missing, malformed,
/// over-sized, non-regular, unreadable or DTD-carrying file is reported as GEN006, and the run goes on with the other imports.
/// Each check runs on the evaluator (the default) and on the walk of the 0.1.x reader, and each names the same file.
/// </summary>
public sealed class ImportReadFailureTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const string GoodImport = "Good.targets";
    private const string GoodProject = "Lib/Lib.csproj";
    private const long ImportLimitBytes = 100L * 1024 * 1024;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_MissingImportedFile_ReportsUnreadableAndKeepsTheProject(bool followImports)
    {
        WriteImportWithOtherImports("Missing.targets", content: null);

        ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Missing.targets", reasonPart: null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_MalformedImportedFile_ReportsUnreadableWithTheXmlReason(bool followImports)
    {
        WriteImportWithOtherImports("Broken.targets", "<Project><ItemGroup></Project>");

        ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Broken.targets", "not valid XML");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileWithADtd_ReportsUnreadable(bool followImports)
    {
        WriteImportWithOtherImports("Dtd.targets", "<!DOCTYPE Project [ <!ENTITY name \"value\"> ]>\n<Project />");

        ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Dtd.targets", reasonPart: null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileLargerThanTheLimit_ReportsUnreadableNamingTheLimit(bool followImports)
    {
        WriteImportWithOtherImports("Huge.targets", content: null);
        SpecialFiles.CreateSparseFile(solution.PathOf("App/Huge.targets"), ImportLimitBytes + 1);

        ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Huge.targets", "larger than");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedNamedPipe_ReportsUnreadableWithoutBlocking(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        WriteImportWithOtherImports("Pipe.targets", content: null);
        SpecialFiles.CreateFifo(solution.PathOf("App/Pipe.targets"));

        ProjectReferences references = ResultAssertions.ValueOf(FileGuardRuns.Completing(
            () => ProjectReads.Read(solution, SdkProject, followImports: followImports)));

        ShouldKeepTheProjectWithOneUnreadableImport(references, followImports, "App/Pipe.targets", "not a regular file");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportNamingADirectory_ReportsUnreadableWithoutBlocking(bool followImports)
    {
        WriteImportWithOtherImports("Folder.targets", content: null);
        Directory.CreateDirectory(solution.PathOf("App/Folder.targets"));

        ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Folder.targets", "not a regular file");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_ImportedFileWithoutReadPermission_ReportsUnreadable(bool followImports)
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Skip("Read permission is removed with a Linux file mode, so the case runs on Linux only.");
            return;
        }

        WriteImportWithOtherImports("Locked.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib\\Lib.csproj")));
        string locked = solution.PathOf("App/Locked.targets");
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            if (CanStillRead(locked))
            {
                Assert.Skip("The run can read a file without read permission, as root does, so the case cannot fail here.");
            }

            ShouldKeepTheProjectWithOneUnreadableImport(ReadSdkProject(followImports), followImports, "App/Locked.targets", reasonPart: null);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    /// <summary>
    /// Writes the Directory.Build.targets of the project, which imports the named file first and the good file second, so that
    /// the run must go on after the failure. The good file references a library that exists, so its edge shows that it did.
    /// </summary>
    /// <param name="name">The name of the file that the Directory.Build.targets imports first.</param>
    /// <param name="content">The content of the named file, or null when the test writes that file itself.</param>
    private void WriteImportWithOtherImports(string name, string? content)
    {
        if (content is not null)
        {
            solution.WriteText($"App/{name}", content);
        }

        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(ProjectXml.Import(name), ProjectXml.Import(GoodImport)));
        solution.WriteText("App/" + GoodImport, ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib\\Lib.csproj")));
        solution.WriteText(GoodProject, ProjectXml.Document());
        solution.WriteText(SdkProject, ProjectXml.Document());
    }

    /// <summary>
    /// Tells whether a file can still be read with its read permission removed, which a process with root rights can do.
    /// </summary>
    /// <param name="path">The full path of the file.</param>
    /// <returns>True when the file reads without an error.</returns>
    private static bool CanStillRead(string path)
    {
        try
        {
            File.ReadAllText(path);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks that a project with one unreadable import gives one GEN006 finding for it, and that the run goes on with the good
    /// import: an edge on the evaluator, and a GEN005 finding on the walk of the 0.1.x reader, which follows no edge.
    /// </summary>
    /// <param name="references">The references of the project.</param>
    /// <param name="followImports">Whether the project was read with the evaluator.</param>
    /// <param name="include">The solution-relative path that the GEN006 finding names.</param>
    /// <param name="reasonPart">Text the reason must hold, or null when the reason is not checked here.</param>
    private static void ShouldKeepTheProjectWithOneUnreadableImport(
        ProjectReferences references,
        bool followImports,
        string include,
        string? reasonPart)
    {
        UnresolvedReference finding = ImportFindings.Unreadable(references).Single();
        finding.Include.ShouldBeSamePathAs(include);
        if (reasonPart is not null)
        {
            finding.Reason.ShouldContain(reasonPart);
        }

        if (followImports)
        {
            ProjectReads.TextOf(references.Resolved).ShouldBe([GoodProject]);
        }
        else
        {
            ImportFindings.Unfollowed(references).Single().Include.ShouldBeSamePathAs("App/" + GoodImport);
        }
    }

    private ProjectReferences ReadSdkProject(bool followImports)
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: followImports));
    }
}

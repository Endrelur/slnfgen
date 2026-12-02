using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that two imports whose names differ only in case are two files where the disk tells them apart. Names are compared
/// without case only where the platform does so, so the case-sensitive disk of Linux must not merge them.
/// </summary>
public sealed class ImportNameCaseTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";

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
    public void Read_ImportsThatDifferOnlyInCase_AreTwoFilesOnACaseSensitiveDisk(bool followImports)
    {
        if (IsCaseInsensitiveDisk())
        {
            Assert.Skip("The disk of this run ignores case in names, so two names that differ in case are one file here.");
        }

        solution.WriteText("App/Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Shared.targets"),
            ProjectXml.Import("shared.targets")));
        solution.WriteText("App/Shared.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib1\\Lib1.csproj")));
        solution.WriteText("App/shared.targets", ProjectXml.PlainDocument(ProjectXml.Reference("..\\Lib2\\Lib2.csproj")));
        solution.WriteText("Lib1/Lib1.csproj", ProjectXml.Document());
        solution.WriteText("Lib2/Lib2.csproj", ProjectXml.Document());
        solution.WriteText(SdkProject, ProjectXml.Document());

        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: followImports));

        ImportFindings.Unreadable(references).ShouldBeEmpty();
        if (followImports)
        {
            ProjectReads.TextOf(references.Resolved).OrderBy(path => path, StringComparer.Ordinal)
                .ShouldBe(["Lib1/Lib1.csproj", "Lib2/Lib2.csproj"]);
        }
        else
        {
            // The walk follows no edge: each of the two files is reported for its own reference.
            ImportFindings.Unfollowed(references).Select(finding => finding.Include).OrderBy(path => path, StringComparer.Ordinal)
                .ShouldBe(["App/Shared.targets", "App/shared.targets"]);
        }
    }

    /// <summary>
    /// Tells whether the disk of the test folder answers a name in another case with the same file.
    /// </summary>
    /// <returns>True on a case-insensitive disk, such as the default on Windows and macOS.</returns>
    private bool IsCaseInsensitiveDisk()
    {
        solution.WriteText("CaseProbe.txt", string.Empty);
        return File.Exists(solution.PathOf("caseprobe.TXT"));
    }
}

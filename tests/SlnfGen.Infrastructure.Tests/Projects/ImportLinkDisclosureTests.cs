using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that a failure about an imported file says nothing about a file outside the solution, also when the solution reaches
/// that file through a symbolic link inside it: the size, the existence, the kind and the permissions of the target stay
/// hidden, and a file outside that is not XML gets the same generic phrase. A link whose target is inside keeps the detail.
/// </summary>
public sealed class ImportLinkDisclosureTests : IDisposable
{
    private const string SdkProject = "App/App.csproj";
    private const string Generic = "could not be read";
    private const int ImportedFileLimitBytes = 10 * 1024 * 1024;

    private readonly TempDirectory solution = new();
    private readonly TempDirectory outside = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
        outside.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_LinkToAnOutsideFileOverTheLimit_GivesTheGenericPhrase(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string target = outside.WriteText("big.props", new string(' ', ImportedFileLimitBytes + 1));
        string reason = ReasonForLinkTo(target, followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("bytes");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_LinkToAMissingOutsideFile_GivesTheGenericPhrase(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string reason = ReasonForLinkTo(Path.Combine(outside.FullPath, "nope.props"), followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("No such file");
        reason.ShouldNotContain("accessed");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_LinkToAnOutsideFolder_GivesTheGenericPhrase(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string reason = ReasonForLinkTo(outside.FullPath, followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("folder");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_LinkToAnOutsideFileWithoutPermission_GivesTheGenericPhrase(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux() || !OperatingSystem.IsLinux())
        {
            return;
        }

        string target = outside.WriteText("closed.props", "<Project />");
        File.SetUnixFileMode(target, UnixFileMode.None);
        string reason = ReasonForLinkTo(target, followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("denied");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_FolderLinkThatLeadsOutside_GivesTheGenericPhrase(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        outside.WriteText("big.props", new string(' ', ImportedFileLimitBytes + 1));
        Directory.CreateSymbolicLink(Path.Combine(solution.FullPath, "linked"), outside.FullPath);
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Import("linked/big.props")));
        solution.WriteText(SdkProject, ProjectXml.Document());

        string reason = Reason(followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("bytes");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_LinkToAnInsideFileOverTheLimit_KeepsTheDetail(bool followImports)
    {
        if (!FileGuardRuns.RequireLinux())
        {
            return;
        }

        string target = solution.WriteText("data/big.props", new string(' ', ImportedFileLimitBytes + 1));
        string reason = ReasonForLinkTo(target, followImports);

        reason.ShouldContain("bytes, which is larger than");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Read_OutsideFileThatIsNotXml_GivesTheGenericPhrase(bool followImports)
    {
        string target = outside.WriteText("plain.props", "this is not XML\n");
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Import(target)));
        solution.WriteText(SdkProject, ProjectXml.Document());

        string reason = Reason(followImports);

        reason.ShouldContain(Generic);
        reason.ShouldNotContain("XML");
    }

    private string ReasonForLinkTo(string target, bool followImports)
    {
        File.CreateSymbolicLink(Path.Combine(solution.FullPath, "link.props"), target);
        solution.WriteText("Directory.Build.props", ProjectXml.PlainDocument(ProjectXml.Import("link.props")));
        solution.WriteText(SdkProject, ProjectXml.Document());
        return Reason(followImports);
    }

    private string Reason(bool followImports)
    {
        ProjectReferences references = ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: followImports));
        return ImportFindings.Unreadable(references).ShouldHaveSingleItem().Reason;
    }
}

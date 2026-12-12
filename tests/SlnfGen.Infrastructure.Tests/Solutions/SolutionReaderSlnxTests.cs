using Shouldly;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Solutions;

/// <summary>
/// Checks that the solution reader lists the projects of a <c>.slnx</c> file, including projects in nested folders,
/// and leaves out folders and loose files.
/// </summary>
public sealed class SolutionReaderSlnxTests : IDisposable
{
    private const string SolutionWithNestedFolders = """
        <Solution>
          <Folder Name="/Libraries/">
            <Project Path="Libraries\Lib\Lib.csproj" />
          </Folder>
          <Folder Name="/Libraries/Nested/">
            <Project Path="Libraries/Nested/Deep.csproj" />
          </Folder>
          <Folder Name="/src/">
            <Project Path="src/App/App.csproj" />
          </Folder>
          <Project Path="..\Outside\Outside.csproj" />
          <File Path=".editorconfig" />
        </Solution>
        """;

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Read_NestedFoldersAndLooseFiles_ListsOnlyProjects()
    {
        string solutionPath = directory.WriteText("App.slnx", SolutionWithNestedFolders);

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        model.Projects.Select(project => project.Value).ShouldBe(
        [
            "../Outside/Outside.csproj",
            "Libraries/Lib/Lib.csproj",
            "Libraries/Nested/Deep.csproj",
            "src/App/App.csproj",
        ]);
    }

    [Fact]
    public void Read_BackslashPath_ReturnsForwardSlashes()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Project Path="Libraries\Lib\Lib.csproj" />
            </Solution>
            """);

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        model.Projects.Select(project => project.Value).ShouldBe(["Libraries/Lib/Lib.csproj"]);
    }

    [Fact]
    public void Read_ProjectWithUnknownExtensionAndNoType_ListsTheProject()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/C/C.csproj" />
              <Project Path="src/G/G.proj" />
              <Project Path="src/P/P.pyproj" />
            </Solution>
            """);

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        model.Projects.Select(project => project.Value).ShouldBe(
        [
            "src/C/C.csproj",
            "src/G/G.proj",
            "src/P/P.pyproj",
        ]);
    }

    [Fact]
    public void Read_SameProjectListedTwiceInOneFile_FailsWithSolutionUnreadable()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/App/App.csproj" />
              <Project Path="src/App/App.csproj" />
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
    }

    [Fact]
    public void Read_MalformedXml_FailsWithSolutionUnreadable()
    {
        string solutionPath = directory.WriteText("App.slnx", "<Solution><Project Path=</Solution>");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Path.ShouldBe(solutionPath);
    }

    [Fact]
    public void Read_MissingFile_FailsWithSolutionNotFound()
    {
        string solutionPath = directory.PathOf("Missing.slnx");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
    }

    [Fact]
    public void ReadFile_ProjectsInDocumentOrder_ReturnsThePathsAsWritten()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Folder Name="/Libs/">
                <Project Path="libs\B\B.csproj" />
              </Folder>
              <Project Path="A/A.csproj" />
              <Folder Name="/Apps/">
                <Project Path="Apps/C/C.csproj" />
              </Folder>
            </Solution>
            """);

        List<string> paths = PathsOf(ResultAssertions.ValueOf(SlnxProjectReader.ReadFile(solutionPath)));

        paths.ShouldBe([@"libs\B\B.csproj", "A/A.csproj", "Apps/C/C.csproj"]);
    }

    [Fact]
    public void Read_DtdPresent_FailsNamingTheLine()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <?xml version="1.0"?>
            <!DOCTYPE Solution>
            <Solution>
              <Project Path="src/App/App.csproj" />
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("has a DTD on line 2");
    }

    [Fact]
    public void Read_ExternalEntity_FailsAndDoesNotResolveIt()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <!DOCTYPE Solution [
              <!ENTITY secret SYSTEM "file:///etc/hostname">
            ]>
            <Solution>
              <Project Path="&secret;" />
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("has a DTD on line 1");
    }

    [Fact]
    public void Read_RootIsNotSolution_FailsNamingTheRootAndTheLine()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Root>
              <Project Path="src/App/App.csproj" />
            </Root>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("<Root>");
        error.Message.ShouldContain("on line 1");
    }

    [Fact]
    public void Read_ProjectWithoutPath_FailsNamingTheLine()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/App/App.csproj" />
              <Project Type="{00000000-0000-0000-0000-000000000000}" />
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("without a Path attribute on line 3");
    }

    [Fact]
    public void Read_NotWellFormedXml_FailsWithTheLineOfTheError()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Project Path="src/App/App.csproj" />
              <Project Path=
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("is not valid XML");

        // The parser reports the line where it found the unexpected token, which is the closing tag on line 4.
        error.Message.ShouldContain("Line 4");
    }

    [Fact]
    public void Read_TwoProjectsWithOneNameInOneFolder_FailsNamingTheNameFolderAndLine()
    {
        string solutionPath = directory.WriteText("App.slnx", """
            <Solution>
              <Folder Name="/Tools/">
                <Project Path="x/Util.csproj" />
                <Project Path="y/Util.vbproj" />
              </Folder>
            </Solution>
            """);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("project name 'Util' more than once in the solution folder '/Tools/'");
        error.Message.ShouldContain("on line 4");
    }

    [Fact]
    public void Read_EmptyFile_FailsWithSolutionUnreadable()
    {
        string solutionPath = directory.WriteText("App.slnx", string.Empty);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
    }

    [Fact]
    public void Read_ElementNestedBeyondTheLimit_FailsWithTheLimit()
    {
        // A skipped element is read to its end, so its nesting is bounded as well.
        string deepContent = string.Concat(Enumerable.Repeat("<Level>", 70))
            + string.Concat(Enumerable.Repeat("</Level>", 70));
        string solutionPath = directory.WriteText("App.slnx", $"<Solution><Properties>{deepContent}</Properties></Solution>");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("64 levels deep");
    }

    // A solution with more Project elements than the cap is refused with the cap and the line of the first project past it.
    [Fact]
    public void ReadFile_MoreProjectsThanTheCap_FailsNamingTheCapAndTheLine()
    {
        string projects = string.Concat(Enumerable.Range(1, 4).Select(index => $"  <Project Path=\"p{index}/p{index}.csproj\" />\n"));
        string solutionPath = directory.WriteText("App.slnx", $"<Solution>\n{projects}</Solution>\n");

        Error error = ResultAssertions.ErrorOf(SlnxProjectReader.ReadFile(
            solutionPath,
            new SlnxReadLimits(MaxProjects: 3, MaxPathLength: 4096)));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("more than 3 projects");
        error.Message.ShouldContain("line 5");
    }

    [Fact]
    public void ReadFile_ProjectsAtTheCap_AreAllRead()
    {
        string projects = string.Concat(Enumerable.Range(1, 3).Select(index => $"  <Project Path=\"p{index}/p{index}.csproj\" />\n"));
        string solutionPath = directory.WriteText("App.slnx", $"<Solution>\n{projects}</Solution>\n");

        List<string> paths = PathsOf(ResultAssertions.ValueOf(SlnxProjectReader.ReadFile(
            solutionPath,
            new SlnxReadLimits(MaxProjects: 3, MaxPathLength: 4096))));

        paths.Count.ShouldBe(3);
    }

    // The standard cap is 200,000 projects. The file holds 200,001, so the reader refuses it at the last line.
    [Fact]
    public void Read_MoreProjectsThanTheStandardCap_FailsNamingTheCapAndTheLine()
    {
        string projects = string.Concat(Enumerable.Range(1, 200_001).Select(index => $"  <Project Path=\"p{index}.csproj\" />\n"));
        string solutionPath = directory.WriteText("App.slnx", $"<Solution>\n{projects}</Solution>\n");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("more than 200000 projects");
        error.Message.ShouldContain("line 200002");
    }

    // A Path attribute longer than 4096 characters is refused with its line, before the path is resolved.
    [Fact]
    public void Read_PathLongerThanTheLimit_FailsNamingTheLimitAndTheLine()
    {
        string longPath = new string('a', 4097) + ".csproj";
        string solutionPath = directory.WriteText("App.slnx", $"<Solution>\n  <Project Path=\"{longPath}\" />\n</Solution>\n");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Message.ShouldContain("longer than 4096 characters on line 2");
    }

    private static List<string> PathsOf(IReadOnlyList<SolutionEntry> entries)
    {
        return entries.Select(entry => entry.Path).ToList();
    }
}

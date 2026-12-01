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
}

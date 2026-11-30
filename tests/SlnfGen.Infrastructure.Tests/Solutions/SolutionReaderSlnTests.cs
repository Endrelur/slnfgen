using Shouldly;
using SlnfGen.Contracts.Solutions;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Solutions;
using SlnfGen.Infrastructure.Tests.Support;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Solutions;

/// <summary>
/// Checks that the solution reader lists the projects of a <c>.sln</c> file, leaving out solution folders and solution
/// items, with paths relative to the solution folder.
/// </summary>
public sealed class SolutionReaderSlnTests : IDisposable
{
    private const string FolderTypeId = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}";
    private const string CSharpProjectTypeId = "{9A19103F-16F7-4668-BE54-9A1E7A4F7556}";

    private readonly TempDirectory directory = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        directory.Dispose();
    }

    [Fact]
    public void Read_SolutionWithFolders_ListsOnlyProjects()
    {
        string solutionPath = WriteSln(SolutionWithFoldersAndItems);

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["../Outside/Outside.csproj", "Libraries/Lib/Lib.csproj", "src/App/App.csproj"]);
    }

    [Fact]
    public void Read_SolutionModel_CarriesFullPathAndDirectory()
    {
        string solutionPath = WriteSln(SolutionWithFoldersAndItems);

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        model.FullPath.ShouldBe(solutionPath);
        model.Directory.ShouldBe(directory.FullPath);
    }

    [Fact]
    public void Read_Projects_AreSortedIgnoringCase()
    {
        string solutionPath = WriteSln(SolutionWithProjects(
            ("B", "b\\B.csproj"),
            ("A", "A\\A.csproj"),
            ("C", "c\\C.csproj")));

        SolutionModel model = ResultAssertions.ValueOf(new SolutionReader().Read(solutionPath));

        ProjectTextsOf(model).ShouldBe(["A/A.csproj", "b/B.csproj", "c/C.csproj"]);
    }

    [Fact]
    public void Read_MissingFile_FailsWithSolutionNotFound()
    {
        string solutionPath = directory.PathOf("Missing.sln");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionNotFound);
        error.Path.ShouldBe(solutionPath);
    }

    [Fact]
    public void Read_MalformedFile_FailsWithSolutionUnreadable()
    {
        string solutionPath = WriteSln("Microsoft Visual Studio Solution File\nProject(\"{broken\n");

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Path.ShouldBe(solutionPath);
    }

    [Fact]
    public void Read_UnknownExtension_FailsWithSolutionUnreadable()
    {
        string solutionPath = directory.WriteText("App.txt", SolutionWithFoldersAndItems);

        Error error = ResultAssertions.ErrorOf(new SolutionReader().Read(solutionPath));

        error.Code.ShouldBe(ErrorCode.SolutionUnreadable);
        error.Path.ShouldBe(solutionPath);
    }

    private string WriteSln(string content)
    {
        return directory.WriteText("App.sln", content);
    }

    private static List<string> ProjectTextsOf(SolutionModel model)
    {
        return model.Projects.Select(project => project.Value).ToList();
    }

    private static string SolutionWithFoldersAndItems =>
        SlnDocument(
            $"Project(\"{FolderTypeId}\") = \"Libraries\", \"Libraries\", \"{{11111111-1111-1111-1111-111111111111}}\"",
            "EndProject",
            $"Project(\"{CSharpProjectTypeId}\") = \"App\", \"src\\App\\App.csproj\", \"{{22222222-2222-2222-2222-222222222222}}\"",
            "EndProject",
            $"Project(\"{CSharpProjectTypeId}\") = \"Lib\", \"Libraries\\Lib\\Lib.csproj\", \"{{33333333-3333-3333-3333-333333333333}}\"",
            "EndProject",
            $"Project(\"{CSharpProjectTypeId}\") = \"Outside\", \"..\\Outside\\Outside.csproj\", \"{{44444444-4444-4444-4444-444444444444}}\"",
            "EndProject",
            $"Project(\"{FolderTypeId}\") = \"Items\", \"Items\", \"{{55555555-5555-5555-5555-555555555555}}\"",
            "\tProjectSection(SolutionItems) = preProject",
            "\t\t.editorconfig = .editorconfig",
            "\tEndProjectSection",
            "EndProject");

    private static string SolutionWithProjects(params (string Name, string Path)[] projects)
    {
        List<string> lines = [];
        for (int index = 0; index < projects.Length; index++)
        {
            string guid = $"{{{index:D8}-0000-0000-0000-000000000000}}";
            lines.Add($"Project(\"{CSharpProjectTypeId}\") = \"{projects[index].Name}\", \"{projects[index].Path}\", \"{guid}\"");
            lines.Add("EndProject");
        }

        return SlnDocument([.. lines]);
    }

    private static string SlnDocument(params string[] projectLines)
    {
        return "Microsoft Visual Studio Solution File, Format Version 12.00\n"
            + "# Visual Studio Version 17\n"
            + string.Join("\n", projectLines) + "\n"
            + "Global\n"
            + "EndGlobal\n";
    }
}

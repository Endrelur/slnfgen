using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that the evaluator parses each imported file once per run: the projects below a shared Directory.Build.targets
/// reach the same files, and a file that several projects reach is parsed on the first request only.
/// </summary>
public sealed class SharedImportParseTests : IDisposable
{
    private const int SharedFiles = 2;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_TwoProjectsBelowTheSameDirectoryBuildTargets_ParsesTheSharedFilesOnce()
    {
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Parts\\Part1.targets"),
            ProjectXml.Reference("Lib\\Lib.csproj")));
        solution.WriteText("Parts/Part1.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Part\\Part.csproj")));
        solution.WriteText("src/A/A.csproj", ProjectXml.Document());
        solution.WriteText("src/B/B.csproj", ProjectXml.Document());
        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);

        Read(reader, "src/A/A.csproj");
        run.ParsedCount.ShouldBe(SharedFiles, "the Directory.Build.targets and the file it imports are parsed by the first project");

        Read(reader, "src/B/B.csproj");
        run.ParsedCount.ShouldBe(SharedFiles, "the second project reuses both parsed files");
    }

    private void Read(ProjectReferenceReader reader, string path)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.FullPath,
            Project: ProjectPath.From(path),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        ResultAssertions.ValueOf(reader.Read(request));
    }
}

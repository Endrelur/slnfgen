using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects;

/// <summary>
/// Checks that an imported file is parsed once per run, whatever the number of projects below it, and that reading the
/// projects in parallel gives the same references as reading them in sequence.
/// </summary>
public sealed class ImportCacheTests : IDisposable
{
    private const int ProjectCount = 40;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Read_TwoProjectsBelowTheSameDirectoryBuildTargets_ParsesEachFileOnce()
    {
        WriteSharedTargets();
        WriteSdkProject("src/A/A.csproj");
        WriteSdkProject("src/B/B.csproj");
        var index = new ImportIndex();
        var reader = new ProjectReferenceReader(index, new EvaluationRun(), followImports: false);

        Read(reader, "src/A/A.csproj");
        index.ParsedFileCount.ShouldBe(2);

        Read(reader, "src/B/B.csproj");
        index.ParsedFileCount.ShouldBe(2);
    }

    [Fact]
    public void Read_ProjectsReadInParallel_MatchTheSequentialResults()
    {
        WriteSharedTargets();
        var paths = new List<string>();
        for (int index = 0; index < ProjectCount; index++)
        {
            string path = $"Projects/P{index:D2}/P{index:D2}.csproj";
            WriteSdkProject(path);
            paths.Add(path);
        }

        var sequentialReader = new ProjectReferenceReader(new ImportIndex(), new EvaluationRun(), followImports: false);
        var sequential = paths.Select(path => Read(sequentialReader, path)).ToList();

        var parallelReader = new ProjectReferenceReader(new ImportIndex(), new EvaluationRun(), followImports: false);
        var parallel = new Result<ProjectReferences>[paths.Count];
        Parallel.For(0, paths.Count, new ParallelOptions { MaxDegreeOfParallelism = 8 }, index =>
        {
            parallel[index] = Read(parallelReader, paths[index]);
        });

        for (int index = 0; index < paths.Count; index++)
        {
            ResultAssertions.ValueOf(parallel[index]).Unresolved
                .ShouldBe(ResultAssertions.ValueOf(sequential[index]).Unresolved, customMessage: paths[index]);
        }
    }

    [Fact]
    public void Read_ProjectsWhoseWalksShareAFile_ParseTheSharedFileOnce()
    {
        WriteSharedTargets();
        solution.WriteText("src/Plain/Plain.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <Import Project="Extra.targets" />
            </Project>
            """);
        solution.WriteText("src/Plain/Extra.targets", ProjectXml.PlainDocument());
        WriteSdkProject("src/Sdk/Sdk.csproj");
        var index = new ImportIndex();
        var reader = new ProjectReferenceReader(index, new EvaluationRun(), followImports: false);

        // The first project walks from its own plain import, so it reads the Directory.Build.targets, the file it imports and
        // its own import. The second project walks from its Directory.Build.targets alone: a different walk that must reuse them.
        Read(reader, "src/Plain/Plain.csproj");
        index.ParsedFileCount.ShouldBe(3);

        Read(reader, "src/Sdk/Sdk.csproj");
        index.ParsedFileCount.ShouldBe(3);
    }

    private void WriteSharedTargets()
    {
        solution.WriteText("Directory.Build.targets", ProjectXml.PlainDocument(
            ProjectXml.Import("Parts\\Part1.targets"),
            ProjectXml.Reference("Lib\\Lib.csproj")));
        solution.WriteText("Parts/Part1.targets", ProjectXml.PlainDocument(ProjectXml.Reference("Part\\Part.csproj")));
    }

    private void WriteSdkProject(string path)
    {
        solution.WriteText(path, ProjectXml.Document());
    }

    private Result<ProjectReferences> Read(ProjectReferenceReader reader, string path)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.FullPath,
            Project: ProjectPath.From(path),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return reader.Read(request);
    }
}

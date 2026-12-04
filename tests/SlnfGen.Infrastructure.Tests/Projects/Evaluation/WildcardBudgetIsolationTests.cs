using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Domain.Results;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;
using System.Text;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that the entries the wildcards of one project read are charged to that project's evaluation only: a project that
/// spends its budget does not take wildcards from another project, and the references do not depend on the order or the
/// number of threads that read the projects.
/// </summary>
public sealed class WildcardBudgetIsolationTests : IDisposable
{
    private const int Pairs = 4;

    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void HostileProject_ThatSpendsItsBudget_LeavesAnotherProjectsWildcardFollowed()
    {
        WriteRepository(pairs: 1);
        ProjectReferenceReader reader = Reader();

        ProjectReferences hostile = ResultAssertions.ValueOf(Read(reader, "H0/H0.csproj"));
        ProjectReferences victim = ResultAssertions.ValueOf(Read(reader, "V0/V0.csproj"));

        Edges(victim).ShouldBe(["B/B.csproj"]);
        Findings(victim, UnresolvedReferenceKind.WildcardLimit).ShouldBeEmpty();
        UnresolvedReference finding = Findings(hostile, UnresolvedReferenceKind.WildcardLimit).ShouldHaveSingleItem();
        finding.Reason.ShouldContain("../big/**/*.none2");
    }

    [Fact]
    public void Projects_ReadInSequenceOrInParallel_GiveTheSameReferences()
    {
        WriteRepository(Pairs);
        List<string> paths = [.. Enumerable.Range(0, Pairs).SelectMany(index => new[] { $"H{index}/H{index}.csproj", $"V{index}/V{index}.csproj" })];

        string sequential = Describe(ReadAll(paths, threads: 1));
        string threeThreads = Describe(ReadAll(paths, threads: 3));
        string fiveThreads = Describe(ReadAll(paths, threads: 5));

        threeThreads.ShouldBe(sequential);
        fiveThreads.ShouldBe(sequential);
        sequential.ShouldContain("V3/V3.csproj -> B/B.csproj");
    }

    private void WriteRepository(int pairs)
    {
        // Each walk of big reads 16 entries (its root and 15 folders), within the bounds of one walk; two walks spend more than
        // the 25 entries that one evaluation may read.
        for (int index = 0; index < 15; index++)
        {
            Directory.CreateDirectory(Path.Combine(folder.FullPath, "big", $"d{index:D2}"));
        }

        folder.WriteText("B/B.csproj", SdkProject(string.Empty));
        for (int index = 0; index < pairs; index++)
        {
            folder.WriteText($"H{index}/H{index}.csproj", SdkProject("""
                <Import Project="../big/**/*.none1" />
                <Import Project="../big/**/*.none2" />
                """));
            folder.WriteText($"V{index}/V{index}.csproj", SdkProject("""<ItemGroup><ProjectReference Include="../B/**/*.csproj" /></ItemGroup>"""));
        }
    }

    private List<(string Path, ProjectReferences References)> ReadAll(List<string> paths, int threads)
    {
        ProjectReferenceReader reader = Reader();
        var results = new ProjectReferences[paths.Count];
        Parallel.For(0, paths.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, index =>
        {
            results[index] = ResultAssertions.ValueOf(Read(reader, paths[index]));
        });
        return [.. paths.Zip(results)];
    }

    private static string Describe(List<(string Path, ProjectReferences References)> results)
    {
        var text = new StringBuilder();
        foreach ((string path, ProjectReferences references) in results)
        {
            foreach (string edge in Edges(references))
            {
                text.Append(path).Append(" -> ").AppendLine(edge);
            }

            foreach (UnresolvedReference finding in references.Unresolved)
            {
                text.Append(path).Append(' ').Append(finding.Kind).Append(' ').AppendLine(finding.Reason);
            }
        }

        return text.ToString();
    }

    private static ProjectReferenceReader Reader()
    {
        var run = new EvaluationRun
        {
            Wildcards = new WildcardCache(maxMatches: 10)
            {
                Budget = new WalkBudget(maxDirectories: 20, maxEntries: 100, maxDepth: 128, maxEvaluationEntries: 25)
            }
        };
        return new ProjectReferenceReader(new ImportIndex(), run, followImports: true);
    }

    private Result<ProjectReferences> Read(ProjectReferenceReader reader, string path)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: folder.FullPath,
            Project: ProjectPath.From(path),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        return reader.Read(request);
    }
}

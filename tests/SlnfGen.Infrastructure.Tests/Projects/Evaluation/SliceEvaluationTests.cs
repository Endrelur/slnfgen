using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that the evaluator works on the slice of the import chain: only the statements that can change a ProjectReference
/// are evaluated, and a statement that reads only chain-level values is evaluated once per chain.
/// </summary>
public sealed class SliceEvaluationTests : IDisposable
{
    private const string ProjectA = "src/A/A.csproj";
    private const string ProjectB = "src/B/B.csproj";
    private const string ReferenceWhenFlavourIsSet = """
        <ItemGroup Condition="'$(Flavour)' == 'yes'">
          <ProjectReference Include="$(MSBuildThisFileDirectory)Far/Far.csproj" />
        </ItemGroup>
        """;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void StatementOutsideTheSlice_IsNeverEvaluated()
    {
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));
        int few = EvaluationsFor(unrelatedDefinitions: 1);
        int many = EvaluationsFor(unrelatedDefinitions: 50);

        many.ShouldBe(few);
    }

    [Fact]
    public void ChainLevelStatement_IsEvaluatedOncePerChain()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(Base)' == ''">
              <Flavour>yes</Flavour>
            </PropertyGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));
        solution.WriteText(ProjectB, SdkProject(string.Empty));
        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);

        ReadWith(reader, ProjectA);
        int afterFirst = run.Memo.Evaluations;
        ProjectReferences second = ReadWith(reader, ProjectB);

        afterFirst.ShouldBeGreaterThan(0);
        run.Memo.Evaluations.ShouldBe(afterFirst);
        Edges(second).ShouldBeSamePathsAs(["Far/Far.csproj"]);
        ReportsUndefined(second, "Base").ShouldBeTrue();
    }

    [Fact]
    public void ProjectSpecificStatement_IsEvaluatedForEachProject()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(MSBuildProjectName)' == 'A'">
              <Flavour>yes</Flavour>
            </PropertyGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));
        solution.WriteText(ProjectB, SdkProject(string.Empty));
        var reader = new ProjectReferenceReader(new ImportIndex(), new EvaluationRun(), followImports: true);

        Edges(ReadWith(reader, ProjectA)).ShouldBeSamePathsAs(["Far/Far.csproj"]);
        Edges(ReadWith(reader, ProjectB)).ShouldBeEmpty();
    }

    private static Dictionary<string, string> NoProperties()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    private static bool ReportsUndefined(ProjectReferences references, string name)
    {
        return Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Exists(finding => string.Equals(finding.Include, name, StringComparison.Ordinal));
    }

    private int EvaluationsFor(int unrelatedDefinitions)
    {
        string definitions = string.Concat(Enumerable.Range(0, unrelatedDefinitions).Select(index =>
            $"<Unrelated{index} Condition=\"'$(Other{index})' == ''\">$(Other{index})</Unrelated{index}>"));
        solution.WriteText("Directory.Build.props", PlainFile($"<PropertyGroup>{definitions}</PropertyGroup>"));
        var run = new EvaluationRun();
        ReadWith(new ProjectReferenceReader(new ImportIndex(), run, followImports: true), ProjectA);
        return run.Memo.Evaluations;
    }

    private ProjectReferences ReadWith(ProjectReferenceReader reader, string projectPath)
    {
        var request = new ProjectReadRequest(
            SolutionDirectory: solution.FullPath,
            Project: ProjectPath.From(projectPath),
            Properties: NoProperties());
        return ResultAssertions.ValueOf(reader.Read(request));
    }
}

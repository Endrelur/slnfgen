using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the cost of the operating-system dimension (accuracy-gaps, design "Cost model", scenarios 75 and 77): a project whose
/// operating-system reads change nothing that it reports is evaluated once, the other systems share that evaluation, and the work
/// done for them does not grow with the number of projects. Only a project whose result differs is evaluated per system. Each
/// result equals the one of a run that evaluates every system on its own.
/// </summary>
public sealed class SharedOperatingSystemTests : IDisposable
{
    private const string Chain = """
        <PropertyGroup>
          <Flavor Condition="$([MSBuild]::IsOSPlatform('Windows'))">win</Flavor>
          <Flavor Condition="!$([MSBuild]::IsOSPlatform('Windows'))">unix</Flavor>
        </PropertyGroup>
        <ItemGroup>
          <ProjectReference Include="$(MSBuildThisFileDirectory)src/Common/Common.csproj" Condition="'$(Flavor)' != 'none'" />
          <ProjectReference Include="$(MSBuildThisFileDirectory)src/WinOnly/WinOnly.csproj" Condition="'$(UsesWinOnly)' == 'true' and '$(Flavor)' == 'win'" />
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

    [Theory]
    [InlineData(2)]
    [InlineData(6)]
    public void ProjectsBelowAChainWhoseSystemReadChangesNothing_AreEvaluatedOnceEach(int projects)
    {
        WriteChain(projects, usingWinOnly: 0);
        var run = new EvaluationRun();

        List<ProjectReferences> results = ReadAll(run, projects);

        run.PassCount.ShouldBe(projects);
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(0);
        run.Dimensions.Of(EvaluationDimension.SharedOperatingSystem).ShouldBe(2 * projects);
        foreach (ProjectReferences references in results)
        {
            Edges(references).ShouldBeSamePathsAs(["src/Common/Common.csproj", "src/Lib/Lib.csproj"]);
            Findings(references, UnresolvedReferenceKind.OperatingSystemEdge).ShouldBeEmpty();
        }
    }

    [Fact]
    public void WorkForTheOtherSystems_DoesNotGrowWithTheProjects()
    {
        // The chain has three statements whose inputs differ by system: the two Flavor conditions and the item condition that
        // reads Flavor (UsesWinOnly is undefined, so the second item is false whatever Flavor is). Each is evaluated once for
        // each other system (2 x 3 = 6), and the remembered outcome answers every further project.
        WriteChain(projects: 6, usingWinOnly: 0);
        var few = new EvaluationRun();
        var many = new EvaluationRun();

        ReadAll(few, projects: 1);
        ReadAll(many, projects: 6);

        many.SystemViewEvaluations.ShouldBeGreaterThan(0);
        few.SystemViewEvaluations.ShouldBe(many.SystemViewEvaluations);
        many.SystemViewEvaluations.ShouldBeLessThanOrEqualTo(2 * 4);
    }

    [Fact]
    public void OnlyTheProjectsWhoseReferencesDependOnTheSystem_AreEvaluatedPerSystem()
    {
        // P0 and P1 set UsesWinOnly, so the WinOnly edge exists only under windows for them; the other four share one evaluation.
        WriteChain(projects: 6, usingWinOnly: 2);
        var run = new EvaluationRun();

        List<ProjectReferences> results = ReadAll(run, projects: 6);

        run.PassCount.ShouldBe(4 + (2 * 3));
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(2 * 2);
        run.Dimensions.Of(EvaluationDimension.SharedOperatingSystem).ShouldBe(4 * 2);
        for (int index = 0; index < results.Count; index++)
        {
            List<string> reasons = [.. Findings(results[index], UnresolvedReferenceKind.OperatingSystemEdge).Select(finding => finding.Reason)];
            reasons.ShouldBe(index < 2 ? ["exists only under windows"] : []);
        }
    }

    [Fact]
    public void SharedAndSeparateRuns_GiveTheSameReferencesAndFindingsInTheSameOrder_ForTheChainShapes()
    {
        WriteChain(projects: 4, usingWinOnly: 1);

        ShouldMatchSeparateRun(Enumerable.Range(0, 4).Select(ProjectOf));
    }

    [Theory]
    [MemberData(nameof(HostileShapes))]
    public void HostileShape_GivesTheSameResultAsSeparateEvaluations(string name)
    {
        (string chain, string body) = SystemChains.Shapes[name];
        solution.WriteText("Directory.Build.props", PlainFile(chain));
        solution.WriteText("eng/Windows.props", PlainFile("<ItemGroup><ProjectReference Include=\"$(MSBuildThisFileDirectory)../src/Win/Win.csproj\" /></ItemGroup>"));
        solution.WriteText(ProjectOf(0), SdkProject(body));

        (EvaluationRun shared, EvaluationRun separate) = ShouldMatchSeparateRun([ProjectOf(0)]);

        // The invariant, not a number: sharing never takes more passes than evaluating each system on its own.
        shared.PassCount.ShouldBeLessThanOrEqualTo(separate.PassCount);
    }

    [Fact]
    public void ConfiguredSystems_ShareTheEvaluationAmongThemselves()
    {
        WriteChain(projects: 1, usingWinOnly: 0);
        var run = new EvaluationRun();
        IReadOnlyDictionary<string, string> properties = Properties((SlnfGenConfig.OperatingSystemsProperty, "linux;osx"));

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectOf(0), properties);

        Edges(references).ShouldBeSamePathsAs(["src/Common/Common.csproj", "src/Lib/Lib.csproj"]);
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.SharedOperatingSystem).ShouldBe(1);
    }

    [Fact]
    public void SharedEvaluationsOverTheLimit_AreCutAtTheSamePlace_AsSeparateEvaluations()
    {
        // Scenario 27 with an operating-system read that changes nothing: 3 x 3 x (1 + 8) = 81 evaluations are needed, the
        // first 64 count, and windows alone runs passes: its 27 evaluations.
        string frameworks = string.Join(';', Enumerable.Range(1, 8).Select(index => $"f{index}"));
        solution.WriteText("Directory.Build.props", PlainFile(Chain));
        solution.WriteText(ProjectOf(0), SdkProject(
            $"<PropertyGroup><Configurations>Debug;Release;Checked</Configurations><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>\n"
            + "<ItemGroup><ProjectReference Include=\"../B/B.csproj\" Condition=\"'$(TargetFramework)' == 'f8' and '$(Configuration)' == 'Checked'\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectOf(0));

        run.PassCount.ShouldBe(27);
        references.Unresolved.Count(reference => reference.Kind == UnresolvedReferenceKind.DimensionLimit).ShouldBe(1);
        ShouldMatchSeparateRun([ProjectOf(0)]);
    }

    /// <summary>
    /// Gets the names of the shapes that a shared evaluation must not get wrong.
    /// </summary>
    /// <returns>The names.</returns>
    public static TheoryData<string> HostileShapes()
    {
        return [.. SystemChains.Shapes.Keys];
    }

    private static string ProjectOf(int index)
    {
        return $"src/P{index}/P{index}.csproj";
    }

    private void WriteChain(int projects, int usingWinOnly)
    {
        solution.WriteText("Directory.Build.props", PlainFile(Chain));
        for (int index = 0; index < projects; index++)
        {
            string flag = index < usingWinOnly ? "<PropertyGroup><UsesWinOnly>true</UsesWinOnly></PropertyGroup>\n" : string.Empty;
            solution.WriteText(ProjectOf(index), SdkProject(flag + "<ItemGroup><ProjectReference Include=\"../Lib/Lib.csproj\" /></ItemGroup>"));
        }
    }

    private List<ProjectReferences> ReadAll(EvaluationRun run, int projects)
    {
        return [.. Enumerable.Range(0, projects).Select(index => DimensionReads.Read(solution, run, ProjectOf(index)))];
    }

    private (EvaluationRun Shared, EvaluationRun Separate) ShouldMatchSeparateRun(IEnumerable<string> projects)
    {
        var shared = new EvaluationRun();
        var separate = new EvaluationRun { SharesSystems = false };
        solution.WriteText("src/Win/Win.csproj", SdkProject(string.Empty));
        foreach (string project in projects)
        {
            ProjectReferences expected = DimensionReads.Read(solution, separate, project);
            ProjectReferences actual = DimensionReads.Read(solution, shared, project);

            actual.Resolved.Select(path => path.Value).ToList().ShouldBe(expected.Resolved.Select(path => path.Value).ToList(), project);
            actual.Unresolved.ToList().ShouldBe(expected.Unresolved.ToList(), project);
        }

        return (shared, separate);
    }
}

using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.DimensionReads;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the bounds and the sharing of the dimension evaluations: the limit of 64 evaluations per project, hostile framework
/// lists, the memo across frameworks, and a chain shared by a project that enumerates the framework and one that does not.
/// </summary>
public sealed class DimensionLimitTests : IDisposable
{
    private const string Project = "A/A.csproj";
    private const int EvaluationLimit = 64;
    private const int FinishBoundSeconds = 120;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void FrameworkListAtTheLimit_RunsSixtyFourEvaluations_AndReportsTheLimitOnce()
    {
        // Scenario 27 in T1: 64 entries need 1 + 64 = 65 evaluations; the first 64 run (the outer and 63 frameworks).
        string frameworks = string.Join(';', Enumerable.Range(1, EvaluationLimit).Select(index => $"f{index}"));
        WriteProject($"""
            <PropertyGroup><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>
            <ItemGroup><ProjectReference Include="..\$(TargetFramework)\$(TargetFramework).csproj" Condition="'$(TargetFramework)' != ''" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(EvaluationLimit - 1);
        run.PassCount.ShouldBe(EvaluationLimit);
        references.Resolved.Count.ShouldBe(EvaluationLimit - 1);
        Edges(references).ShouldNotContain(path => path.Contains($"f{EvaluationLimit}.csproj", StringComparison.Ordinal));
        Findings(references, UnresolvedReferenceKind.DimensionLimit).ShouldHaveSingleItem().Reason.ShouldContain("TargetFramework");
    }

    [Fact]
    public async Task FrameworkListOfAHundredThousandEntries_StaysWithinTheLimit()
    {
        string frameworks = string.Join(';', Enumerable.Range(1, 100_000).Select(index => $"f{index}"));
        WriteProject($"""
            <PropertyGroup><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'f1'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        bool finished = await WithinBound.FinishesAsync(() => ReadIn(run, Project), FinishBoundSeconds);

        finished.ShouldBeTrue();
        run.PassCount.ShouldBeLessThanOrEqualTo(EvaluationLimit);
    }

    [Fact]
    public async Task DeeplyNestedFrameworkList_StaysWithinTheLimit()
    {
        // Each level doubles the list, so the text would grow to 2^40 entries without the length limit of a value.
        string levels = string.Concat(Enumerable.Range(1, 40).Select(level => $"<L{level}>$(L{level - 1});$(L{level - 1})</L{level}>"));
        WriteProject($"""
            <PropertyGroup><L0>net8.0;net472</L0>{levels}<TargetFrameworks>$(L40)</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        bool finished = await WithinBound.FinishesAsync(() => ReadIn(run, Project), FinishBoundSeconds);

        finished.ShouldBeTrue();
        run.PassCount.ShouldBeLessThanOrEqualTo(EvaluationLimit);
    }

    [Fact]
    public void MemoEntryOfOneFramework_IsNotReusedForAnother()
    {
        // Scenario 86 with TargetFramework: an imported condition reads the framework; one run equals two runs of its own.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(TargetFramework)' == 'net472'"><UseC>true</UseC></PropertyGroup>
            """));
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(UseC)' == 'true'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(UseC)' != 'true'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        List<string> together = Sorted(ReadIn(new EvaluationRun(), Project));
        List<string> apart = [
            .. Sorted(ReadIn(new EvaluationRun(), Project, Properties(("TargetFramework", "net8.0")))),
            .. Sorted(ReadIn(new EvaluationRun(), Project, Properties(("TargetFramework", "net472")))),
        ];

        together.ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
        together.ShouldBe(apart.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList());
    }

    private void WriteProject(string body)
    {
        solution.WriteText(Project, SdkProject(body));
    }

    private ProjectReferences ReadIn(EvaluationRun run, string path, IReadOnlyDictionary<string, string>? properties = null)
    {
        return DimensionReads.Read(solution, run, path, properties);
    }
}

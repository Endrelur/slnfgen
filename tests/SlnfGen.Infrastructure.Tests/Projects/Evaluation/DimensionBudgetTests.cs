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
/// Checks the evaluation budget when several dimensions are enumerated at once: the exact count of evaluations against the limit
/// of 64 (configurations, platforms and target frameworks together), and hostile lists that stay bounded.
/// </summary>
public sealed class DimensionBudgetTests : IDisposable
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
    public void FourConfigurationsFourPlatformsThreeFrameworks_IsExactlyTheLimit_AndNoFindingIsReported()
    {
        // 4 x 4 outer evaluations, each with 3 framework evaluations: 16 + 48 = 64 exactly. The probe (Debug, AnyCPU) is one of the
        // 16 outer evaluations, so it is not counted twice.
        WriteProject("""
            <PropertyGroup><Configurations>Debug;Release;Checked;Profile</Configurations><Platforms>AnyCPU;x64;ARM64;x86</Platforms><TargetFrameworks>f1;f2;f3</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Profile' and '$(Platform)' == 'x86' and '$(TargetFramework)' == 'f3'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["B/B.csproj"]);
        run.PassCount.ShouldBe(EvaluationLimit);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(48);
        Findings(references, UnresolvedReferenceKind.DimensionLimit).ShouldBeEmpty();
    }

    [Fact]
    public void FiveConfigurationsFourPlatformsThreeFrameworks_RunsTheLimit_AndReportsItOnce()
    {
        // 20 outer evaluations and 60 framework evaluations need 80: the first 64 run, and one finding names the dimensions.
        WriteProject("""
            <PropertyGroup><Configurations>Debug;Release;Checked;Profile;Retail</Configurations><Platforms>AnyCPU;x64;ARM64;x86</Platforms><TargetFrameworks>f1;f2;f3</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Retail' and '$(Platform)' == 'x86' and '$(TargetFramework)' == 'f3'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        run.PassCount.ShouldBe(EvaluationLimit);
        Findings(references, UnresolvedReferenceKind.DimensionLimit).ShouldHaveSingleItem().Reason.ShouldContain("Configuration");
    }

    [Fact]
    public async Task ConfigurationsAndFrameworksOfHundredsOfEntries_StayWithinTheLimit()
    {
        // Both lists are enumerated (each fits the 4,096 characters of a followed value), so the limit cuts the product.
        string configurations = string.Join(';', Enumerable.Range(1, 500).Select(index => $"c{index}"));
        string frameworks = string.Join(';', Enumerable.Range(1, 500).Select(index => $"f{index}"));
        WriteProject($"""
            <PropertyGroup><Configurations>{configurations}</Configurations><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'c2' and '$(TargetFramework)' == 'f2'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        bool finished = await WithinBound.FinishesAsync(() => ReadIn(run, Project), FinishBoundSeconds);

        finished.ShouldBeTrue();
        run.PassCount.ShouldBe(EvaluationLimit);
        run.Dimensions.Of(EvaluationDimension.Configuration).ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task ConfigurationsOfAHundredThousandEntries_IsUnknownAndStaysBounded()
    {
        // A list longer than a followed value is Unknown, as any value is, so it is not enumerated: the evaluation keeps the 0.2.0
        // behaviour for Configuration (the SDK default, Debug) and the framework list is still enumerated up to the limit.
        string configurations = string.Join(';', Enumerable.Range(1, 100_000).Select(index => $"c{index}"));
        string frameworks = string.Join(';', Enumerable.Range(1, 500).Select(index => $"f{index}"));
        WriteProject($"""
            <PropertyGroup><Configurations>{configurations}</Configurations><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'f2'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        bool finished = await WithinBound.FinishesAsync(() => ReadIn(run, Project), FinishBoundSeconds);

        finished.ShouldBeTrue();
        run.PassCount.ShouldBeLessThanOrEqualTo(EvaluationLimit);
        run.Dimensions.Of(EvaluationDimension.Configuration).ShouldBe(0);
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

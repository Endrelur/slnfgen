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
/// Checks the target-framework dimension: a project whose slice reads the framework is evaluated once without it and once per
/// entry of TargetFrameworks, the references are the union, and a project that reads no framework name is evaluated once.
/// </summary>
public sealed class DimensionEvaluationTests : IDisposable
{
    private const string Project = "A/A.csproj";
    private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void MultiTargetProject_IsEvaluatedPerFramework_AndTheReferencesAreUnioned()
    {
        // Scenario 7, the O1 repository: the oracle gives A, B, C, D; 0.2.0 gives A, D and GEN007 for TargetFramework.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472;net8.0-android</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="$(TargetFramework.Contains('-android'))"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'"><ProjectReference Include="..\D\D.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj", "D/D.csproj"]);
        UndefinedNames(references).ShouldNotContain("TargetFramework", Comparer);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(3);
        run.PassCount.ShouldBe(4);
    }

    [Fact]
    public void OuterEvaluation_ContributesItsEdges()
    {
        // Scenario 8: the outer evaluation has no TargetFramework, as in MSBuild; the oracle gives A, B, Outer.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == ''"><ProjectReference Include="..\Outer\Outer.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj", "Outer/Outer.csproj"]);
    }

    [Fact]
    public void SingleTargetFramework_IsEvaluatedOnce()
    {
        // Scenario 9: a framework name is read, but TargetFramework is set, so there is nothing to enumerate.
        WriteProject("""
            <PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net8.0'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        Sorted(ReadIn(run, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(0);
    }

    [Fact]
    public void TargetFrameworksThatNoStatementReads_IsEvaluatedOnce()
    {
        // Scenario 9: the slice reads no framework name, so the list is not enumerated.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        Sorted(ReadIn(run, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(0);
    }

    [Fact]
    public void UnknownTargetFrameworks_KeepsTheIdentifierUnknown_AndIsEvaluatedOnce()
    {
        // Scenario 10: the list cannot be decided, so the 0.2.0 behaviour stays: the identifier is unknown, the edge is kept
        // and the condition is reported.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>$([System.Environment]::GetEnvironmentVariable('FRAMEWORKS'))</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'"><ProjectReference Include="..\D\D.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["D/D.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldNotBeEmpty();
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(0);
    }

    [Fact]
    public void ConfiguredTargetFramework_FixesTheDimension()
    {
        // Scenario 11: one evaluation with the configured value.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net8.0'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project, Properties(("TargetFramework", "net472")));

        Sorted(references).ShouldBeSamePathsAs(["C/C.csproj"]);
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(0);
    }

    [Fact]
    public void RemoveUnderOneFramework_RemovesTheEdgeOnlyInThatEvaluation()
    {
        // Scenario 12: the oracle gives A, B, C.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup><ProjectReference Include="..\B\B.csproj" /><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Remove="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' != 'net472'"><ProjectReference Remove="..\C\C.csproj" /></ItemGroup>
            """);

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
    }

    [Fact]
    public void InnerTargetFramework_IsGlobal_SeenByDirectoryBuildProps_AndNotOverriddenByTheProject()
    {
        // Scenario 13: the oracle gives A, B, C.
        solution.WriteText("Directory.Build.props", PlainFile("<PropertyGroup><SeenInProps>$(TargetFramework)</SeenInProps></PropertyGroup>"));
        WriteProject("""
            <PropertyGroup>
              <TargetFrameworks>net8.0;net472</TargetFrameworks>
              <TargetFramework Condition="'$(TargetFramework)' == 'net472'">net8.0</TargetFramework>
            </PropertyGroup>
            <ItemGroup Condition="'$(SeenInProps)' == 'net472'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
    }

    [Fact]
    public void FrameworkListDefinedThroughAProperty_IsKeptOnTheSlice_AndEnumerated()
    {
        // Scenario 81: only TargetFramework is read; the list comes from Directory.Build.props through a property of an
        // imported file. The oracle gives A, B.
        solution.WriteText("eng/Versions.props", PlainFile("<PropertyGroup><LibFrameworks>net8.0;net472</LibFrameworks></PropertyGroup>"));
        solution.WriteText("Directory.Build.props", PlainFile("""
            <Import Project="eng/Versions.props" />
            <PropertyGroup><TargetFrameworks>$(LibFrameworks)</TargetFrameworks></PropertyGroup>
            """));
        WriteProject("""<ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>""");

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void FrameworkEntryWithADefinedProperty_IsEnumerated()
    {
        // Scenario 82, the O12 repository (R1 r1-tfm): NetCurrent comes from a file that is read. The oracle gives A, B, C.
        solution.WriteText("eng/Versions.props", PlainFile("<PropertyGroup><NetCurrent>net8.0</NetCurrent></PropertyGroup>"));
        solution.WriteText("Directory.Build.props", PlainFile("""<Import Project="eng/Versions.props" />"""));
        WriteProject(NetCurrentProject);

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
        UndefinedNames(references).ShouldBeEmpty();
    }

    [Fact]
    public void FrameworkEntryWithAnUndefinedProperty_IsNotEnumerated_AndThePropertyIsReported()
    {
        // Scenario 82: with NetCurrent undefined, '-windows' is not a framework, so only net472 is evaluated.
        WriteProject(NetCurrentProject);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["C/C.csproj"]);
        UndefinedNames(references).ShouldBe(["NetCurrent"]);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(1);
    }

    [Fact]
    public void FrameworkEntryWithAnUndefinedPropertyThroughAnotherProperty_IsNotEnumerated()
    {
        // Scenario 82, the mark carried by an assignment: the entry reaches TargetFrameworks through LibFrameworks.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup><LibFrameworks>$(NetCurrent)-windows;net472</LibFrameworks></PropertyGroup>
            """));
        WriteProject("""
            <PropertyGroup><TargetFrameworks>$(LibFrameworks)</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(TargetFramework)' == '-windows'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        Sorted(ReadIn(run, Project)).ShouldBeSamePathsAs(["C/C.csproj"]);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(1);
    }

    [Fact]
    public void MultiTargetProjectThatReadsNoFramework_IsEvaluatedOncePerConfiguration()
    {
        // The configuration is enumerated, so the walk runs. The slice reads TargetFrameworks, which makes the outer evaluation
        // cross-targeting, but no name derived from TargetFramework: each configuration is evaluated once, with no per-framework
        // inner evaluation. A walk that enumerated the frameworks of every cross-targeting outer evaluation would add four.
        WriteProject("""
            <PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Release' and '$(TargetFrameworks)' == 'net8.0;net472'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        Sorted(ReadIn(run, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
        run.PassCount.ShouldBe(2);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(0);
    }

    [Fact]
    public void UndefinedTargetFramework_InAWalkOfAConfiguration_IsReported()
    {
        // The walk evaluates a project that is not multi-target with TargetFramework undefined, as the configuration gives no framework.
        // Only the outer evaluation of a multi-target project leaves that read without a finding, so this one is reported.
        WriteProject("""
            <ItemGroup Condition="'$(Configuration)' == 'Release' and '$(TargetFramework)' == 'net8.0'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        ProjectReferences references = ReadIn(new EvaluationRun(), Project);

        Sorted(references).ShouldBeEmpty();
        UndefinedNames(references).ShouldContain("TargetFramework", Comparer);
    }

    private const string NetCurrentProject = """
        <PropertyGroup><TargetFrameworks>$(NetCurrent)-windows;net472</TargetFrameworks></PropertyGroup>
        <ItemGroup Condition="'$(TargetFramework)' == '$(NetCurrent)-windows'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
        <ItemGroup Condition="'$(TargetFramework)' == 'net472'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
        """;

    private void WriteProject(string body)
    {
        solution.WriteText(Project, SdkProject(body));
    }

    private ProjectReferences ReadIn(EvaluationRun run, string path, IReadOnlyDictionary<string, string>? properties = null)
    {
        return DimensionReads.Read(solution, run, path, properties);
    }
}

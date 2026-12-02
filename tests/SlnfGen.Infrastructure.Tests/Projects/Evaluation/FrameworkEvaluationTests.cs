using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the framework values that the SDK derives from TargetFramework: they are set after the project body, so only the
/// Directory.Build.targets sees them, and they come from the first entry of TargetFrameworks when that is used.
/// </summary>
public sealed class FrameworkEvaluationTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";
    private static readonly StringComparer Comparer = StringComparer.Ordinal;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void TargetFrameworkIdentifier_IsEmptyForDirectoryBuildProps_AndSetForDirectoryBuildTargets()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup><SeenByProps>$(TargetFrameworkIdentifier)</SeenByProps></PropertyGroup>
            <ItemGroup Condition="'$(SeenByProps)' == '.NETCoreApp'"><ProjectReference Include="Props.csproj" /></ItemGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'"><ProjectReference Include="Targets.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Targets.csproj"]);
    }

    [Fact]
    public void FirstEntryOfTargetFrameworks_DecidesTheIdentifierAndTheVersion()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETFramework' and '$(TargetFrameworkVersion)' == 'v4.8'">
              <ProjectReference Include="Framework.csproj" />
            </ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup><TargetFrameworks>net48;net10.0</TargetFrameworks></PropertyGroup>"));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Framework.csproj"]);
    }

    [Fact]
    public void NonLiteralTargetFramework_MakesTheIdentifierUnknown_KeepsTheEdgeAndReportsTheCondition()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == ''"><ProjectReference Include="Empty.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject("<PropertyGroup><TargetFramework>$(DefaultNetCoreTargetFramework)</TargetFramework></PropertyGroup>"));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Empty.csproj"]);
        Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty).Select(reference => reference.Include)
            .ShouldContain("DefaultNetCoreTargetFramework", Comparer);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldNotBeEmpty();
    }

    [Fact]
    public void TargetFrameworkFromConfig_IsUsedForTheTable()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(TargetFrameworkIdentifier)' == '.NETCoreApp'"><ProjectReference Include="Core.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath, Properties(("TargetFramework", "net10.0")))).ShouldBeSamePathsAs(["src/A/Core.csproj"]);
    }
}

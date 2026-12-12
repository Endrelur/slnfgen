using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the findings contract of the slice: an undefined property or an undecided construct is reported only when it can
/// change a ProjectReference.
/// </summary>
public sealed class SliceFindingTests : IDisposable
{
    private const string ProjectA = "src/A/A.csproj";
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
    public void UnsupportedConstructOutsideTheSlice_IsNotReported()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))">
              <Unrelated>$([System.IO.File]::ReadAllText('x'))</Unrelated>
            </PropertyGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));

        ProjectReferences references = Read(solution, ProjectA);

        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldBeEmpty();
        Findings(references, UnresolvedReferenceKind.UnsupportedConstruct).ShouldBeEmpty();
    }

    [Fact]
    public void UnknownConditionOnTheSlice_IsReportedAndKeepsTheReference()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="$([MSBuild]::VersionGreaterThanOrEquals('1', '2'))">
              <Flavour>yes</Flavour>
            </PropertyGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));

        ProjectReferences references = Read(solution, ProjectA);

        Edges(references).ShouldBeSamePathsAs(["Far/Far.csproj"]);
        Findings(references, UnresolvedReferenceKind.UnknownCondition).ShouldNotBeEmpty();
    }

    [Fact]
    public void UndefinedPropertyReadByARelevantCondition_IsReported()
    {
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet));
        solution.WriteText(ProjectA, SdkProject(string.Empty));

        ProjectReferences references = Read(solution, ProjectA);

        ReportsUndefined(references, "Flavour").ShouldBeTrue();
    }

    [Fact]
    public void UndefinedPropertyReadOnlyByAnIrrelevantCondition_IsNotReported()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(Flavour)' == 'yes'">
              <Unrelated>on</Unrelated>
            </PropertyGroup>
            """));
        solution.WriteText(ProjectA, SdkProject("<ItemGroup><ProjectReference Include=\"../B/B.csproj\" /></ItemGroup>"));

        ProjectReferences references = Read(solution, ProjectA);

        ReportsUndefined(references, "Flavour").ShouldBeFalse();
    }

    [Fact]
    public void EnvironmentVariableNamedLikeARelevantProperty_DoesNotChangeTheEdges()
    {
        const string variable = "SlnfGenSliceFlavour";
        solution.WriteText("Directory.Build.targets", PlainFile(ReferenceWhenFlavourIsSet.Replace("Flavour", variable, StringComparison.Ordinal)));
        solution.WriteText(ProjectA, SdkProject(string.Empty));
        string? previous = Environment.GetEnvironmentVariable(variable);
        Environment.SetEnvironmentVariable(variable, "yes");
        try
        {
            ProjectReferences references = Read(solution, ProjectA);

            Edges(references).ShouldBeEmpty();
            ReportsUndefined(references, variable).ShouldBeTrue();
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    private static bool ReportsUndefined(ProjectReferences references, string name)
    {
        return Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Exists(finding => string.Equals(finding.Include, name, StringComparison.Ordinal));
    }
}

using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks how properties are evaluated: document order, the place where each file's value is seen, the configuration winning,
/// the reserved properties and undefined properties.
/// </summary>
public sealed class PropertyEvaluationTests : IDisposable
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
    public void Body_LastAssignmentWinsInDocumentOrder()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><Dir>First/</Dir><Dir>Second/</Dir></PropertyGroup>
            <ItemGroup><ProjectReference Include="$(Dir)Lib.csproj" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Second/Lib.csproj"]);
    }

    [Fact]
    public void Items_SeeAPropertyDefinedBelowThem_BecauseItemsAreEvaluatedAfterTheProperties()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$(Late)Lib.csproj" /></ItemGroup>
            <PropertyGroup><Late>X/</Late></PropertyGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/X/Lib.csproj"]);
    }

    [Fact]
    public void DirectoryBuildProps_CannotSeeAPropertyOfTheProjectBody()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup><Copy>$(BodyDir)</Copy></PropertyGroup>
            <ItemGroup><ProjectReference Include="$(Copy)Lib.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><BodyDir>Body/</BodyDir></PropertyGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Lib.csproj"]);
        Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty).Select(reference => reference.Include)
            .ShouldContain("BodyDir", Comparer);
    }

    [Fact]
    public void DirectoryBuildTargets_CanSeeAPropertyOfTheProjectBody()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup><ProjectReference Include="$(BodyDir)Lib.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><BodyDir>Body/</BodyDir></PropertyGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/Body/Lib.csproj"]);
    }

    [Fact]
    public void ConfigProperties_WinOverAProjectAssignment()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <PropertyGroup><Dir>Body/</Dir></PropertyGroup>
            <ItemGroup><ProjectReference Include="$(Dir)Lib.csproj" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath, Properties(("Dir", "Cfg/")))).ShouldBeSamePathsAs(["src/A/Cfg/Lib.csproj"]);
    }

    [Fact]
    public void ReservedProjectProperty_IsTheProjectsOwnName()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup><ProjectReference Include="$(MSBuildProjectName).Lib.csproj" /></ItemGroup>
            """));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["src/A/A.Lib.csproj"]);
    }

    [Fact]
    public void ReservedThisFileDirectory_IsTheFileThatHoldsTheExpression()
    {
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup><ProjectReference Include="$(MSBuildThisFileDirectory)Lib/Lib.csproj" /></ItemGroup>
            """));
        solution.WriteText(ProjectPath, SdkProject(string.Empty));

        Edges(Read(solution, ProjectPath)).ShouldBeSamePathsAs(["Lib/Lib.csproj"]);
    }

    [Fact]
    public void UndefinedProperty_CountsAsEmpty_AndIsListedOnce()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup>
              <ProjectReference Include="$(Missing)Lib.csproj" />
              <ProjectReference Include="$(Missing)Other.csproj" />
            </ItemGroup>
            """));

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Lib.csproj", "src/A/Other.csproj"]);
        Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Count(reference => string.Equals(reference.Include, "Missing", StringComparison.Ordinal))
            .ShouldBe(1);
    }

    [Fact]
    public void UndefinedProperty_ReportsTheLineOfItsFirstUse()
    {
        solution.WriteText(ProjectPath, SdkProject("""
            <ItemGroup>
              <ProjectReference Include="$(Missing)Lib.csproj" />
            </ItemGroup>
            """));

        Findings(Read(solution, ProjectPath), UnresolvedReferenceKind.UndefinedPropertyEmpty)
            .Single(reference => string.Equals(reference.Include, "Missing", StringComparison.Ordinal))
            .Line.ShouldBe(3);
    }

    [Fact]
    public void EnvironmentVariable_WithThePropertyName_DoesNotDefineTheProperty()
    {
        const string name = "TF_BUILD";
        string? previous = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, "true");
        try
        {
            solution.WriteText(ProjectPath, SdkProject("""
                <ItemGroup>
                  <ProjectReference Include="Lib.csproj" Condition=" '$(TF_BUILD)' == 'true' " />
                </ItemGroup>
                """));

            ProjectReferences references = Read(solution, ProjectPath);

            Edges(references).ShouldBeEmpty();
            Findings(references, UnresolvedReferenceKind.UndefinedPropertyEmpty)
                .Count(reference => string.Equals(reference.Include, name, StringComparison.Ordinal))
                .ShouldBe(1);
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, previous);
        }
    }
}

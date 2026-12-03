using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.DimensionReads;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the configuration and platform dimensions (accuracy-gaps T2, G2): a project whose slice reads Configuration or Platform
/// is evaluated for each value that the solution build gives them, with the SDK default values Debug and Release, and AnyCPU,
/// and the references are the union. A configured value fixes the dimension.
/// </summary>
public sealed class ConfigurationDimensionTests : IDisposable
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
    public void ConfigurationVisibleInDirectoryBuildProps_IsEvaluatedForBothDefaults_AndTheReferencesAreUnioned()
    {
        // Scenario 15, the O2 repository: the oracle in union mode gives A, Analyzers, PropsSeen, RelOnly. 0.2.0 gives A.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(Configuration)' == 'Debug'"><SeenInProps>true</SeenInProps></PropertyGroup>
            """));
        WriteProject("""
            <ItemGroup Condition="'$(Configuration)' == 'Debug'"><ProjectReference Include="..\Analyzers\Analyzers.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Release'"><ProjectReference Include="..\RelOnly\RelOnly.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(SeenInProps)' == 'true'"><ProjectReference Include="..\PropsSeen\PropsSeen.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["Analyzers/Analyzers.csproj", "PropsSeen/PropsSeen.csproj", "RelOnly/RelOnly.csproj"]);
        UndefinedNames(references).ShouldNotContain("Configuration", Comparer);
        run.Dimensions.Of(EvaluationDimension.Configuration).ShouldBe(1);
    }

    [Fact]
    public void ConfigurationsDefinedInTheProject_AreTheValuesEvaluated()
    {
        // Scenario 16: Configurations is Debug;Release;Checked, so Checked is evaluated too.
        WriteProject("""
            <PropertyGroup><Configurations>Debug;Release;Checked</Configurations></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Checked'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["C/C.csproj"]);
    }

    [Fact]
    public void ConfiguredConfiguration_FixesTheDimension_AsIn0_2_0()
    {
        // Scenario 17: with Configuration=Debug, the O2 closure is A, Analyzers, PropsSeen, and there is one evaluation.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(Configuration)' == 'Debug'"><SeenInProps>true</SeenInProps></PropertyGroup>
            """));
        WriteProject("""
            <ItemGroup Condition="'$(Configuration)' == 'Debug'"><ProjectReference Include="..\Analyzers\Analyzers.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Release'"><ProjectReference Include="..\RelOnly\RelOnly.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(SeenInProps)' == 'true'"><ProjectReference Include="..\PropsSeen\PropsSeen.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project, Properties(("Configuration", "Debug")));

        Sorted(references).ShouldBeSamePathsAs(["Analyzers/Analyzers.csproj", "PropsSeen/PropsSeen.csproj"]);
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.Configuration).ShouldBe(0);
    }

    [Fact]
    public void ConfigurationCounter_CountsEachOtherConfigurationPerSystem_NotTheFirstOne()
    {
        // With the three default systems and Debug and Release, the evaluations are (windows, Debug) first, then Release on each
        // system, and Debug on linux and osx. The Configuration counter counts the non-first configurations: Release on each of the
        // three systems, which is 3. A counter that also counts Debug on linux and osx would read 5.
        WriteProject("""
            <ItemGroup Condition="$([MSBuild]::IsOSPlatform('Windows')) and '$(Configuration)' == 'Release'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="!$([MSBuild]::IsOSPlatform('Windows')) and '$(Configuration)' == 'Debug'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        Sorted(ReadIn(run, Project)).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
        run.Dimensions.Of(EvaluationDimension.Configuration).ShouldBe(3);
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(4);
    }

    [Fact]
    public void PlatformsDefinedInTheProject_AreTheValuesEvaluated()
    {
        // Scenario 18: Platforms is x64;ARM64, and a reference under Platform == ARM64 is an edge. The oracle in union mode agrees.
        WriteProject("""
            <PropertyGroup><Platforms>x64;ARM64</Platforms></PropertyGroup>
            <ItemGroup Condition="'$(Platform)' == 'ARM64'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(Platform)' == 'x64'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, Project);

        Sorted(references).ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
        UndefinedNames(references).ShouldNotContain("Platform", Comparer);
        run.Dimensions.Of(EvaluationDimension.Platform).ShouldBe(2);
    }

    [Fact]
    public void PlatformWithoutPlatforms_IsAnyCpu_AndTheOnlyValue()
    {
        // Scenario 18, the default: with no Platforms list the one value is AnyCPU, so Platform == 'AnyCPU' is an edge and
        // Platform == 'x64' is not.
        WriteProject("""
            <ItemGroup Condition="'$(Platform)' == 'AnyCPU'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(Platform)' == 'x64'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            """);

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void EnumeratedDimensions_NeverReportConfigurationOrPlatformAsUndefined()
    {
        // Scenario 19: the values are global, so GEN007 names neither Configuration nor Platform.
        WriteProject("""
            <PropertyGroup><Platforms>x64;ARM64</Platforms></PropertyGroup>
            <ItemGroup Condition="'$(Configuration)' == 'Release' and '$(Platform)' == 'x64'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        UndefinedNames(Read(solution, Project)).ShouldBeEmpty();
    }

    [Fact]
    public void ConfigurationsDefinedThroughAProperty_IsKeptOnTheSlice_AndEnumerated()
    {
        // Scenario 81 for Configurations: the list comes from an imported file through a property, and only Configuration is read.
        solution.WriteText("eng/Versions.props", PlainFile("<PropertyGroup><Cfgs>Debug;Checked</Cfgs></PropertyGroup>"));
        solution.WriteText("Directory.Build.props", PlainFile("""
            <Import Project="eng/Versions.props" />
            <PropertyGroup><Configurations>$(Cfgs)</Configurations></PropertyGroup>
            """));
        WriteProject("""<ItemGroup Condition="'$(Configuration)' == 'Checked'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>""");

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["C/C.csproj"]);
    }

    [Fact]
    public void PlatformsDefinedThroughAProperty_IsKeptOnTheSlice_AndEnumerated()
    {
        // Scenario 81 for Platforms: the list comes from an imported file through a property, and only Platform is read.
        solution.WriteText("eng/Versions.props", PlainFile("<PropertyGroup><Plats>x64;ARM64</Plats></PropertyGroup>"));
        solution.WriteText("Directory.Build.props", PlainFile("""
            <Import Project="eng/Versions.props" />
            <PropertyGroup><Platforms>$(Plats)</Platforms></PropertyGroup>
            """));
        WriteProject("""<ItemGroup Condition="'$(Platform)' == 'ARM64'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>""");

        Sorted(Read(solution, Project)).ShouldBeSamePathsAs(["B/B.csproj"]);
    }

    [Fact]
    public void ImportedConditionOnConfiguration_IsNotReusedAcrossConfigurations()
    {
        // Scenario 86: a memo entry made under Debug is not reused under Release. One run equals two runs of their own.
        solution.WriteText("Directory.Build.props", PlainFile("""<PropertyGroup Condition="'$(Configuration)' == 'Release'"><UseC>true</UseC></PropertyGroup>"""));
        WriteProject("""
            <ItemGroup Condition="'$(UseC)' == 'true'"><ProjectReference Include="..\C\C.csproj" /></ItemGroup>
            <ItemGroup Condition="'$(UseC)' != 'true'"><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            """);

        List<string> together = Sorted(ReadIn(new EvaluationRun(), Project));
        List<string> apart = [
            .. Sorted(ReadIn(new EvaluationRun(), Project, Properties(("Configuration", "Debug")))),
            .. Sorted(ReadIn(new EvaluationRun(), Project, Properties(("Configuration", "Release")))),
        ];

        together.ShouldBeSamePathsAs(["B/B.csproj", "C/C.csproj"]);
        together.ShouldBe(apart.Distinct(Comparer).Order(StringComparer.Ordinal).ToList());
    }

    [Fact]
    public void JellyfinShape_TheAnalyzerReferenceUnderDebug_IsAnEdge()
    {
        // The jellyfin shape (Directory.Build.props:23-24, the corpus clone): an item group reads Configuration in the root props
        // and references an analyzer project from the repository folder. 0.2.0 misses it: Configuration is undefined there.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <ItemGroup Condition=" '$(MSBuildProjectName)' != 'Jellyfin.CodeAnalysis' AND '$(Configuration)' == 'Debug' ">
              <ProjectReference Include="$(MSBuildThisFileDirectory)src/Jellyfin.CodeAnalysis/Jellyfin.CodeAnalysis.csproj" OutputItemType="Analyzer" />
            </ItemGroup>
            """));
        WriteProject("<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>");

        ProjectReferences references = Read(solution, Project);

        Sorted(references).ShouldBeSamePathsAs(["src/Jellyfin.CodeAnalysis/Jellyfin.CodeAnalysis.csproj"]);
        UndefinedNames(references).ShouldBeEmpty();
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

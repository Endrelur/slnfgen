using Shouldly;
using SlnfGen.Contracts.Configuration;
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
/// Checks the operating-system dimension (accuracy-gaps T3, scenarios 21 to 25, 27, 83 and 87): the union over windows, linux and osx,
/// the GEN010 reasons for the edges that only some systems add, $(OS), the functions, the configured system, the framework lists that depend
/// on the system, and the exact evaluation counts.
/// </summary>
public sealed class OperatingSystemEvaluationTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";
    private const string SystemsProperty = SlnfGenConfig.OperatingSystemsProperty;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void WindowsAndUnixBranches_GiveBothEdges_AndGen010NamesTheSystemsOfEach()
    {
        // Scenario 21, the O3 shape: Win is added under windows, Unix under linux and osx. No GEN006 for the IsOSPlatform conditions.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Win.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\" />\n"
            + "<ProjectReference Include=\"Unix.csproj\" Condition=\"!$([MSBuild]::IsOSPlatform('Windows'))\" />");
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/Unix.csproj", "src/A/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBe(
            ["exists only under linux, osx", "exists only under windows"],
            ignoreOrder: true);
        references.Unresolved.Where(reference => reference.Kind == UnresolvedReferenceKind.UnknownCondition).ShouldBeEmpty();
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(2);
    }

    [Fact]
    public void OSVariable_IsWindowsNtOnWindowsAndUnixElsewhere()
    {
        // Scenario 22: $(OS) is Windows_NT for windows and Unix for linux and osx.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Win.csproj\" Condition=\"'$(OS)' == 'Windows_NT'\" />\n"
            + "<ProjectReference Include=\"Unix.csproj\" Condition=\"'$(OS)' == 'Unix'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/Unix.csproj", "src/A/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBe(["exists only under linux, osx", "exists only under windows"], ignoreOrder: true);
    }

    [Fact]
    public void UnixLikeAndTheOtherOperatingSystemFunctions_AreDecidedPerSystem_AndAnUnknownNameIsFalse()
    {
        // Scenario 23: IsOSUnixLike, the RuntimeInformation and OperatingSystem functions, and a platform name that no system has.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Unix.csproj\" Condition=\"$([MSBuild]::IsOSUnixLike())\" />\n"
            + "<ProjectReference Include=\"Linux.csproj\" Condition=\"$([System.OperatingSystem]::IsLinux())\" />\n"
            + "<ProjectReference Include=\"Mac.csproj\" Condition=\"$([System.OperatingSystem]::IsMacOS())\" />\n"
            + "<ProjectReference Include=\"Never.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('Plan9'))\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList()
            .ShouldBe(["src/A/Linux.csproj", "src/A/Mac.csproj", "src/A/Unix.csproj"]);
        OperatingSystemReasons(references).ShouldBe(
            ["exists only under linux", "exists only under linux, osx", "exists only under osx"],
            ignoreOrder: true);
    }

    [Fact]
    public void OSPlatformTypeArgument_InTheFunction_IsDecidedPerSystem()
    {
        // Scenarios 87: the type-argument form, inside RuntimeInformation::IsOSPlatform, and the SkiaSharp shape of a name per system.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Win.csproj\" Condition=\"$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::Windows)))\" />\n"
            + "<ProjectReference Include=\"Lin.csproj\" Condition=\"$([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform($([System.Runtime.InteropServices.OSPlatform]::Linux)))\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/Lin.csproj", "src/A/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBe(["exists only under linux", "exists only under windows"], ignoreOrder: true);
        references.Unresolved.Where(reference => reference.Kind == UnresolvedReferenceKind.UnknownCondition).ShouldBeEmpty();
    }

    [Fact]
    public void ConfiguredSystem_FixesTheDimension_AndNoGen010IsReported()
    {
        // Scenario 24, the engine part: with operatingSystems set to linux, the closure is the one of linux and nothing is reported.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Paren.csproj\" Condition=\"'a' == 'a'\" />\n"
            + "<ProjectReference Include=\"Win.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\" />\n"
            + "<ProjectReference Include=\"Unix.csproj\" Condition=\"!$([MSBuild]::IsOSPlatform('Windows'))\" />");
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(
            solution,
            run,
            ProjectPath,
            Properties((SystemsProperty, "linux")));

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/Paren.csproj", "src/A/Unix.csproj"]);
        OperatingSystemReasons(references).ShouldBeEmpty();
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(0);
    }

    [Fact]
    public void ListedSystems_AreTheOnlyOnesEvaluated_AndAnEdgeOfEachIsNotReported()
    {
        // operatingSystems: [linux, osx] evaluates two systems. Unix is in both, so it is not an edge of only some of them; Win is not evaluated.
        // The two systems decide every condition alike, so osx shares the linux evaluation and runs no pass of its own.
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Win.csproj\" Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\" />\n"
            + "<ProjectReference Include=\"Unix.csproj\" Condition=\"!$([MSBuild]::IsOSPlatform('Windows'))\" />");
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath, Properties((SystemsProperty, "linux;osx")));

        Edges(references).ShouldBeSamePathsAs(["src/A/Unix.csproj"]);
        OperatingSystemReasons(references).ShouldBeEmpty();
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.SharedOperatingSystem).ShouldBe(1);
    }

    [Fact]
    public void FrameworkListOfSkiaSharpShape_IsReadPerSystem_AndEveryFrameworkIsEvaluated()
    {
        // Scenario 25: the list of target frameworks depends on the system. Windows has net8.0-windows and net472; linux and osx have net8.0.
        WriteProject(
            "<PropertyGroup Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\"><TargetFrameworks>net8.0-windows;net472</TargetFrameworks></PropertyGroup>\n"
            + "<PropertyGroup Condition=\"!$([MSBuild]::IsOSPlatform('Windows'))\"><TargetFrameworks>net8.0</TargetFrameworks></PropertyGroup>",
            "<ProjectReference Include=\"Win.csproj\" Condition=\"'$(TargetFramework)' == 'net472'\" />\n"
            + "<ProjectReference Include=\"Plain.csproj\" Condition=\"'$(TargetFramework)' == 'net8.0'\" />");
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/Plain.csproj", "src/A/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBe(["exists only under linux, osx", "exists only under windows"], ignoreOrder: true);
        run.Dimensions.Of(EvaluationDimension.TargetFramework).ShouldBe(4);  // windows: 2 entries; linux: 1; osx: 1
    }

    [Fact]
    public void ProjectWithoutAnOperatingSystemRead_IsEvaluatedOnce_AndReportsNothing()
    {
        // The cost of the dimension is zero for a project that reads no operating-system input (scenario 11 and the 0.2.0 path).
        WriteProject(string.Empty, "<ProjectReference Include=\"Plain.csproj\" />");
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Plain.csproj"]);
        OperatingSystemReasons(references).ShouldBeEmpty();
        run.PassCount.ShouldBe(1);
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(0);
    }

    [Fact]
    public void ThreeSystemsThreeConfigurationsOneRealPlatformAndEightFrameworks_ExceedTheLimit_AndAreCountedExactly()
    {
        // Scenario 27: 3 x 3 x (1 + 8) = 81 evaluations; exactly 64 are run, and one dimensionLimit names the dimensions.
        string frameworks = string.Join(';', Enumerable.Range(1, 8).Select(index => $"f{index}"));
        WriteProject(
            $"<PropertyGroup><Configurations>Debug;Release;Checked</Configurations><TargetFrameworks>{frameworks}</TargetFrameworks></PropertyGroup>",
            "<ProjectReference Include=\"B.csproj\" Condition=\"'$(TargetFramework)' == 'f2' and '$(Configuration)' == 'Release' and '$(OS)' == 'Unix'\" />");
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, ProjectPath);

        run.PassCount.ShouldBe(64);
        references.Unresolved.Count(reference => reference.Kind == UnresolvedReferenceKind.DimensionLimit).ShouldBe(1);
    }

    [Fact]
    public void WindowsWithThirtyFrameworksAndTheOthersWithThree_IsThirtyNineEvaluations_NotTheProduct()
    {
        // Scenario 83: the exact form is 31 + 4 + 4 = 39. The product form, 3 x 31 = 93, is above the limit but is not the count.
        string windows = string.Join(';', Enumerable.Range(1, 30).Select(index => $"w{index}"));
        WriteProject(
            $"<PropertyGroup Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\"><TargetFrameworks>{windows}</TargetFrameworks></PropertyGroup>\n"
            + "<PropertyGroup Condition=\"!$([MSBuild]::IsOSPlatform('Windows'))\"><TargetFrameworks>o1;o2;o3</TargetFrameworks></PropertyGroup>",
            "<ProjectReference Include=\"B.csproj\" Condition=\"'$(TargetFramework)' == 'o2' and '$(OS)' == 'Unix'\" />");
        var run = new EvaluationRun();

        ProjectReferences references = ReadIn(run, ProjectPath);

        run.PassCount.ShouldBe(39);
        references.Unresolved.Count(reference => reference.Kind == UnresolvedReferenceKind.DimensionLimit).ShouldBe(0);
    }

    private static List<string> OperatingSystemReasons(ProjectReferences references)
    {
        return Findings(references, UnresolvedReferenceKind.OperatingSystemEdge).Select(reference => reference.Reason).ToList();
    }

    private void WriteProject(string propertyGroup, string items)
    {
        solution.WriteText(ProjectPath, SdkProject($"{propertyGroup}\n<ItemGroup>\n{items}\n</ItemGroup>"));
    }

    private ProjectReferences ReadIn(EvaluationRun run, string path)
    {
        return DimensionReads.Read(solution, run, path, properties: null);
    }
}

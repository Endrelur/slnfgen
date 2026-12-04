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
/// Checks a configured OS property (the <c>OS</c> entry of the config's <c>properties</c>), against MSBuild on Linux with
/// <c>-p:OS=...</c> (the oracle is scripts/msbuild_closure.py with <c>--property OS=...</c>). MSBuild gives the configured value to
/// <c>$(OS)</c> and leaves the operating-system functions on the machine: with <c>OS=Windows_NT</c> on Linux, the closure of a project with
/// <c>$(OS) == 'Windows_NT'</c> and <c>IsOSPlatform('Linux')</c> conditions is the Windows reference and the Linux one. The functions keep
/// the union over the operating systems (design, "Operating system"), so their edges stay as GEN010 information.
/// </summary>
public sealed class ConfiguredOperatingSystemPropertyTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";
    private const string OsProperty = "OS";
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void OSUnix_FixesTheVariable_ThereIsNoWindowsEdge_NoGen010_AndNoEnumeration()
    {
        // (a) MSBuild with -p:OS=Unix: the Windows branch is false, the Unix branch is true, and the dimension is not enumerated: nothing
        // differs by operating system, so one evaluation answers.
        solution.WriteText(ProjectPath, SdkProject(
            "<ItemGroup Condition=\"'$(OS)' == 'Windows_NT'\"><ProjectReference Include=\"../Win/Win.csproj\" /></ItemGroup>\n"
            + "<ItemGroup Condition=\"'$(OS)' == 'Unix'\"><ProjectReference Include=\"../Unix/Unix.csproj\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath, Properties((Name: OsProperty, Value: "Unix")));

        Edges(references).ShouldBeSamePathsAs(["src/Unix/Unix.csproj"]);
        references.Unresolved.ShouldBeEmpty();
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(0);
    }

    [Fact]
    public void OSWindowsNT_FixesTheVariable_TheWindowsEdgeIsDecided_AndNoGen010IsReported()
    {
        // (b) MSBuild with -p:OS=Windows_NT: the Windows branch is decided by the property, so the edge is a plain edge, not GEN010.
        solution.WriteText(ProjectPath, SdkProject(
            "<ItemGroup Condition=\"'$(OS)' == 'Windows_NT'\"><ProjectReference Include=\"../Win/Win.csproj\" /></ItemGroup>\n"
            + "<ItemGroup Condition=\"'$(OS)' == 'Unix'\"><ProjectReference Include=\"../Unix/Unix.csproj\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath, Properties((Name: OsProperty, Value: "Windows_NT")));

        Edges(references).ShouldBeSamePathsAs(["src/Win/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBeEmpty();
        run.Dimensions.Of(EvaluationDimension.OperatingSystem).ShouldBe(0);
    }

    [Fact]
    public void OperatingSystemsLinuxWithOSWindowsNT_IsTheOracleRun_OnLinuxWithTheVariableSet()
    {
        // (c) both given: operatingSystems describes the machine (linux), properties.OS sets the variable. The oracle on Linux with
        // -p:OS=Windows_NT gives A, the Linux edge and the Windows edge (through $(OS)); nothing is reported.
        solution.WriteText(ProjectPath, SdkProject(
            "<ItemGroup Condition=\"'$(OS)' == 'Windows_NT'\"><ProjectReference Include=\"../Win/Win.csproj\" /></ItemGroup>\n"
            + "<ItemGroup Condition=\"$([MSBuild]::IsOSPlatform('Linux'))\"><ProjectReference Include=\"../Lin/Lin.csproj\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(
            solution,
            run,
            ProjectPath,
            Properties((Name: OsProperty, Value: "Windows_NT"), (Name: SlnfGenConfig.OperatingSystemsProperty, Value: "linux")));

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/Lin/Lin.csproj", "src/Win/Win.csproj"]);
        OperatingSystemReasons(references).ShouldBeEmpty();
    }

    [Fact]
    public void OSUnix_DoesNotChangeTheFunctions_TheirWindowsEdgeStaysAGen010Edge()
    {
        // (d) MSBuild on Linux with -p:OS=Unix: IsOSPlatform('Windows') is false, as on Linux without the property. slnfgen keeps the
        // union over the operating systems for the functions, so the Windows edge stays, reported as GEN010, as without the property.
        solution.WriteText(ProjectPath, SdkProject(
            "<ItemGroup Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\"><ProjectReference Include=\"../WinFn/WinFn.csproj\" /></ItemGroup>\n"
            + "<ItemGroup Condition=\"$([MSBuild]::IsOSPlatform('Linux'))\"><ProjectReference Include=\"../LinFn/LinFn.csproj\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath, Properties((Name: OsProperty, Value: "Unix")));

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/LinFn/LinFn.csproj", "src/WinFn/WinFn.csproj"]);
        OperatingSystemReasons(references).ShouldBe(["exists only under windows", "exists only under linux"], ignoreOrder: true);
    }

    [Fact]
    public void OSWindowsNT_DoesNotChangeTheFunctions_TheWindowsEdgeIsStillUnion()
    {
        // (d) the same with -p:OS=Windows_NT: IsOSPlatform('Windows') is still the machine's value (false on Linux), and the union over
        // the systems keeps the Windows edge as GEN010 information, as without the property.
        solution.WriteText(ProjectPath, SdkProject(
            "<ItemGroup Condition=\"$([MSBuild]::IsOSPlatform('Windows'))\"><ProjectReference Include=\"../WinFn/WinFn.csproj\" /></ItemGroup>"));
        var run = new EvaluationRun();

        ProjectReferences references = DimensionReads.Read(solution, run, ProjectPath, Properties((Name: OsProperty, Value: "Windows_NT")));

        Edges(references).ShouldBeSamePathsAs(["src/WinFn/WinFn.csproj"]);
        OperatingSystemReasons(references).ShouldBe(["exists only under windows"]);
    }

    private static List<string> OperatingSystemReasons(ProjectReferences references)
    {
        return Findings(references, UnresolvedReferenceKind.OperatingSystemEdge).Select(finding => finding.Reason).ToList();
    }
}

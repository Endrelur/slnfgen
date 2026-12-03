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
/// Checks that the relevance of a shared chain stays right when one project of the chain enumerates the target framework and
/// another does not, in either order and in parallel.
/// </summary>
public sealed class ChainKeyDimensionTests : IDisposable
{
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ProjectsOfOneChain_OneEnumeratingAndOneNot_GiveTheSameReferencesTogetherAndAlone(bool enumeratingFirst)
    {
        // Scenario 84: the chain is shared, and the set of global names must not leak from one project into the other.
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup Condition="'$(TargetFramework)' == 'net472'"><UseC>true</UseC></PropertyGroup>
            <ItemGroup Condition="'$(UseC)' == 'true'"><ProjectReference Include="$(MSBuildThisFileDirectory)C\C.csproj" /></ItemGroup>
            """));
        solution.WriteText("P/Multi.csproj", SdkProject("<PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup>"));
        solution.WriteText("P/Single.csproj", SdkProject("<PropertyGroup><TargetFramework>net8.0</TargetFramework></PropertyGroup>"));
        string[] order = enumeratingFirst ? ["P/Multi.csproj", "P/Single.csproj"] : ["P/Single.csproj", "P/Multi.csproj"];

        var shared = new EvaluationRun();
        Dictionary<string, List<string>> together = order.ToDictionary(path => path, path => Snapshot(ReadIn(shared, path)), StringComparer.Ordinal);
        Dictionary<string, List<string>> alone = order.ToDictionary(path => path, path => Snapshot(ReadIn(new EvaluationRun(), path)), StringComparer.Ordinal);
        var parallelRun = new EvaluationRun();
        var parallel = new System.Collections.Concurrent.ConcurrentDictionary<string, List<string>>(StringComparer.Ordinal);
        Parallel.ForEach(order, path => parallel[path] = Snapshot(ReadIn(parallelRun, path)));

        Edges(ReadIn(new EvaluationRun(), "P/Multi.csproj")).ShouldBeSamePathsAs(["C/C.csproj"]);
        Edges(ReadIn(new EvaluationRun(), "P/Single.csproj")).ShouldBeEmpty();
        foreach (string path in order)
        {
            together[path].ShouldBe(alone[path], customMessage: path);
            parallel[path].ShouldBe(alone[path], customMessage: path);
        }
    }

    private ProjectReferences ReadIn(EvaluationRun run, string path)
    {
        return Read(solution, run, path);
    }
}

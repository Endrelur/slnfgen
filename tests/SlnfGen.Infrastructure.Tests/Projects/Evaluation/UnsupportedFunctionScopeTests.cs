using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the functions that the evaluator does not decide: a moniker outside the framework table, a function that is not supported,
/// and the architecture (accuracy-gaps T3, scenarios 26, 34, 35 and 37). The item stays, and a finding names the function or the
/// moniker. The evidence field `function` is part of T4.
/// </summary>
public sealed class UnsupportedFunctionScopeTests : IDisposable
{
    private const string ProjectPath = "src/A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void MonikerOutsideTheTable_IsUnknownForTheFrameworkFunction_AndKeepsItsItem()
    {
        // Scenarios 34 and 35: foo1.0 is not in the table, so the answer is Unknown (MSBuild gives Unsupported here).
        WriteProject(
            "<PropertyGroup><M>$([MSBuild]::GetTargetFrameworkIdentifier('foo1.0'))</M></PropertyGroup>",
            "<ProjectReference Include=\"Kept.csproj\" Condition=\"'$(M)' == 'x'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        references.Unresolved.Any(reference => reference.Reason.Contains("outside the framework table", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public void IsTargetFrameworkCompatibleWithAMonikerOutsideTheTable_IsUnknown_AndKeepsItsItem()
    {
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Kept.csproj\" Condition=\"'$([MSBuild]::IsTargetFrameworkCompatible('foo1.0', 'net8.0'))' == 'False'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        references.Unresolved.Any(reference => reference.Reason.Contains("IsTargetFrameworkCompatible", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public void UnsupportedFunction_IsUnknown_KeepsItsItem_AndNamesTheFunctionInTheFinding()
    {
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Kept.csproj\" Condition=\"'$([System.Math]::Max(1, 2))' == '2'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        references.Unresolved.Any(reference => reference.Reason.Contains("System.Math::Max", StringComparison.Ordinal)).ShouldBeTrue();
    }

    [Fact]
    public void OSArchitecture_StaysUnknown_KeepsItsItem_AndIsReported()
    {
        // Scenario 26: RuntimeInformation::OSArchitecture is not a value of the evaluator (there is no architecture dimension).
        WriteProject(
            string.Empty,
            "<ProjectReference Include=\"Kept.csproj\" Condition=\"'$([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture)' == 'X64'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/Kept.csproj"]);
        references.Unresolved.Any(reference => reference.Reason.Contains("OSArchitecture", StringComparison.Ordinal)).ShouldBeTrue();
    }

    private void WriteProject(string propertyGroup, string item)
    {
        string properties = propertyGroup.Length == 0 ? string.Empty : propertyGroup + "\n";
        solution.WriteText(ProjectPath, SdkProject($"{properties}<ItemGroup>\n{item}\n</ItemGroup>"));
    }
}

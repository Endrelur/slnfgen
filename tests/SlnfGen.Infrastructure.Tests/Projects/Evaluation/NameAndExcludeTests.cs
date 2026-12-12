using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks three rules of the evaluator on the default reader: an Exclude removes a literal Include, property names are compared
/// without case in both the reference and the definition, and a framework condition reads the derived identifier.
/// </summary>
public sealed class NameAndExcludeTests : IDisposable
{
    private const string SdkProject = "src/A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void Include_WithAnExcludeOfTheSameLiteralPath_AddsNoEdge()
    {
        solution.WriteText(SdkProject, ProjectXml.Document(
            "    <ProjectReference Include=\"..\\Lib\\Lib.csproj\" Exclude=\"..\\Lib\\Lib.csproj\" />"));

        Edges(Read()).ShouldBeEmpty();
    }

    [Fact]
    public void Include_WithAnExcludeOfAnotherPath_KeepsTheEdge()
    {
        solution.WriteText(SdkProject, ProjectXml.Document(
            "    <ProjectReference Include=\"..\\Lib\\Lib.csproj\" Exclude=\"..\\Other\\Other.csproj\" />"));

        Edges(Read()).ShouldBeSamePathsAs(["src/Lib/Lib.csproj"]);
    }

    [Fact]
    public void PropertyReference_IgnoresTheCaseOfTheDefinition()
    {
        solution.WriteText(SdkProject, ProjectXml.PlainDocument(
            "  <PropertyGroup><libRoot>..\\..\\Lib</libRoot></PropertyGroup>",
            "  <ItemGroup><ProjectReference Include=\"$(LIBROOT)\\Lib.csproj\" /></ItemGroup>"));

        Edges(Read()).ShouldBeSamePathsAs(["Lib/Lib.csproj"]);
    }

    [Fact]
    public void Condition_OnTargetFramework_ReadsTheElementWhateverItsCase()
    {
        solution.WriteText(SdkProject, ProjectXml.PlainDocument(
            "  <PropertyGroup><targetframework>net10.0</targetframework></PropertyGroup>",
            "  <ItemGroup><ProjectReference Include=\"..\\Lib\\Lib.csproj\" Condition=\"'$(TargetFramework)' == 'net10.0'\" /></ItemGroup>"));

        Edges(Read()).ShouldBeSamePathsAs(["src/Lib/Lib.csproj"]);
    }

    [Theory]
    [InlineData("net10.0", ".NETCoreApp", "v10.0")]
    [InlineData("net8.0-windows", ".NETCoreApp", "v8.0")]
    [InlineData("netcoreapp3.1", ".NETCoreApp", "v3.1")]
    [InlineData("netstandard2.0", ".NETStandard", "v2.0")]
    [InlineData("net48", ".NETFramework", "v4.8")]
    [InlineData("NET8.0", ".NETCoreApp", "v8.0")]
    public void TargetFrameworkTable_DerivesTheIdentifierAndVersion(string moniker, string identifier, string version)
    {
        TargetFrameworkTable.TryDerive(moniker, out string derivedIdentifier, out string derivedVersion).ShouldBeTrue();

        derivedIdentifier.ShouldBe(identifier);
        derivedVersion.ShouldBe(version);
    }

    [Theory]
    [InlineData("xyz")]
    [InlineData("4.8")]
    [InlineData("net")]
    public void TargetFrameworkTable_RefusesAnotherName(string moniker)
    {
        TargetFrameworkTable.TryDerive(moniker, out _, out _).ShouldBeFalse();
    }

    private ProjectReferences Read()
    {
        return ResultAssertions.ValueOf(ProjectReads.Read(solution, SdkProject, followImports: true));
    }

    private static List<string> Edges(ProjectReferences references)
    {
        return references.Resolved.Select(path => path.Value).ToList();
    }
}

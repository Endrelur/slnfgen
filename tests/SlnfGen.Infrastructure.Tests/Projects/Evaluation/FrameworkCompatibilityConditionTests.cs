using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks a property condition that calls IsTargetFrameworkCompatible and decides whether an entry is added to TargetFrameworks (accuracy-gaps
/// T3, scenario 88). The shape is the one of SkiaSharp's source/SkiaSharp.Build.props:188. The added entry is enumerated, so its
/// references are found.
/// </summary>
public sealed class FrameworkCompatibilityConditionTests : IDisposable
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
    public void CompatibleEntry_IsAdded_AndItsReferencesAreFound()
    {
        // The previous target net10.0 can use net10.0, so the entry is added and the net10.0 references are found.
        WriteProject(
            "<Previous>net10.0</Previous>",
            "<ProjectReference Include=\"N10.csproj\" Condition=\"'$(TargetFramework)' == 'net10.0'\" />\n"
            + "<ProjectReference Include=\"N8.csproj\" Condition=\"'$(TargetFramework)' == 'net8.0'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).Order(StringComparer.Ordinal).ToList().ShouldBe(["src/A/N10.csproj", "src/A/N8.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    [Fact]
    public void IncompatibleEntry_IsNotAdded_AndItsReferencesAreNotFound()
    {
        // net8.0 cannot use net10.0, so the entry is not added and the net10.0 references are not found.
        WriteProject(
            "<Previous>net8.0</Previous>",
            "<ProjectReference Include=\"N10.csproj\" Condition=\"'$(TargetFramework)' == 'net10.0'\" />\n"
            + "<ProjectReference Include=\"N8.csproj\" Condition=\"'$(TargetFramework)' == 'net8.0'\" />");

        ProjectReferences references = Read(solution, ProjectPath);

        Edges(references).ShouldBeSamePathsAs(["src/A/N8.csproj"]);
        references.Unresolved.ShouldBeEmpty();
    }

    private void WriteProject(string previous, string items)
    {
        string body = "<PropertyGroup>\n"
            + "<TargetFrameworks>net8.0</TargetFrameworks>\n"
            + previous + "\n"
            + "</PropertyGroup>\n"
            + "<PropertyGroup Condition=\"$([MSBuild]::IsTargetFrameworkCompatible('$(Previous)', 'net10.0'))\">\n"
            + "<TargetFrameworks>$(TargetFrameworks);net10.0</TargetFrameworks>\n"
            + "</PropertyGroup>\n"
            + "<ItemGroup>\n" + items + "\n</ItemGroup>";
        solution.WriteText(ProjectPath, SdkProject(body));
    }
}

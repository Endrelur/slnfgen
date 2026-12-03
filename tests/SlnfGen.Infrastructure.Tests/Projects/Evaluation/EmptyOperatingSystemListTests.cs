using Shouldly;
using SlnfGen.Contracts.Configuration;
using SlnfGen.Contracts.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that an empty list of operating systems in the internal property is read as the default, all three, and does not
/// end the run: the configuration once could set it to an empty value (security review F1, exit 70).
/// </summary>
public sealed class EmptyOperatingSystemListTests : IDisposable
{
    private const string Project = "A/A.csproj";

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Theory]
    [InlineData("")]
    [InlineData(";")]
    [InlineData(" ; ")]
    public void EmptyList_IsTheDefault(string value)
    {
        DimensionValues.SystemsOf(Properties((SlnfGenConfig.OperatingSystemsProperty, value))).ShouldBe(OperatingSystems.All);
    }

    [Fact]
    public void EmptyList_EvaluatesTheProjectOverTheDefaultSystems()
    {
        solution.WriteText("B/B.csproj", SdkProject(string.Empty));
        solution.WriteText(Project, SdkProject("""
            <ItemGroup Condition="$([MSBuild]::IsOSPlatform('Linux'))">
              <ProjectReference Include="../B/B.csproj" />
            </ItemGroup>
            """));

        ProjectReferences references = DimensionReads.Read(solution, new EvaluationRun(), Project, Properties((SlnfGenConfig.OperatingSystemsProperty, string.Empty)));

        Edges(references).ShouldBe(["B/B.csproj"]);
    }
}

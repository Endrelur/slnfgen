using Shouldly;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks what the slice of an import chain holds: the definitions that a ProjectReference reads, directly or through other
/// definitions, and nothing else.
/// </summary>
public sealed class ChainSliceTests : IDisposable
{
    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public void ChainSlice_HoldsTheDefinitionsThatReachAReferenceAndNothingElse()
    {
        solution.WriteText("Directory.Build.props", PlainFile("""
            <PropertyGroup>
              <Base>yes</Base>
              <Flavour>$(Base)</Flavour>
              <Unrelated>$(Other)</Unrelated>
            </PropertyGroup>
            """));
        solution.WriteText("Directory.Build.targets", PlainFile("""
            <ItemGroup Condition="'$(Flavour)' == 'yes'">
              <ProjectReference Include="Far/Far.csproj" />
            </ItemGroup>
            """));
        var run = new EvaluationRun();
        string folder = ProjectPath.From(solution.FullPath).Value;
        string? props = run.Probes.FileAbove("Directory.Build.props", folder);
        string? targets = run.Probes.FileAbove("Directory.Build.targets", folder);

        ChainRelevance chain = run.Chains.For(new ChainKey(props, targets, GlobalNames.Of(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))), run);
        IReadOnlyList<Statement> slice = SliceOf(run, props!, chain.Names);

        chain.Names.Contains("Flavour").ShouldBeTrue();
        chain.Names.Contains("Base").ShouldBeTrue();
        chain.Names.Contains("Unrelated").ShouldBeFalse();
        chain.Names.Contains("Other").ShouldBeFalse();
        DefinedNames(slice).ShouldBe(["Base", "Flavour"]);
    }

    private static IReadOnlyList<Statement> SliceOf(EvaluationRun run, string fullPath, RelevantNames names)
    {
        ProjectDocument document = ResultAssertions.ValueOf(run.Document(fullPath));
        FileOutline outline = ResultAssertions.ValueOf(run.Outline(fullPath));
        return run.Slices.Of(document, outline, names, run);
    }

    private static List<string> DefinedNames(IReadOnlyList<Statement> statements)
    {
        List<string> names = [];
        foreach (Statement statement in statements)
        {
            if (statement is PropertyStatement property)
            {
                names.Add(property.Name);
            }
            else if (statement is BlockStatement block)
            {
                names.AddRange(DefinedNames(block.Body));
            }
        }

        return names;
    }
}

using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Projects;
using SlnfGen.Infrastructure.Projects.Evaluation;
using SlnfGen.TestSupport;
using Xunit;
using static SlnfGen.Infrastructure.Tests.Support.EvaluatedReads;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks that the key of a wildcard and its excludes is made once for each set of excludes, not once for each entry of a list
/// that copies the same wildcard many times: the set is sorted and joined once, whatever the number of copies.
/// </summary>
public sealed class WildcardKeyTests : IDisposable
{
    private readonly TempDirectory folder = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        folder.Dispose();
    }

    [Fact]
    public void ListThatCopiesAWildcard_MakesTheKeyOfItsExcludesOnce()
    {
        // Five copies of @(L) give 32 entries of one wildcard with the same three excludes; the reference adds one more.
        folder.WriteText("Libs/Keep.csproj", SdkProject(string.Empty));
        folder.WriteText("Libs/Skip.csproj", SdkProject(string.Empty));
        string copies = string.Concat(Enumerable.Repeat("<L Include=\"@(L)\" />", 5));
        folder.WriteText("A/A.csproj", SdkProject($$"""
            <ItemGroup>
              <L Include="../Libs/*.csproj" Exclude="../x/a*.cs;../x/b*.cs;../x/c*.cs" />
              {{copies}}
            </ItemGroup>
            <ItemGroup><ProjectReference Include="@(L)" Exclude="../Libs/Skip.csproj" /></ItemGroup>
            """));
        var run = new EvaluationRun();
        var reader = new ProjectReferenceReader(new ImportIndex(), run, followImports: true);

        ProjectReferences references = ResultAssertions.ValueOf(reader.Read(new ProjectReadRequest(
            SolutionDirectory: folder.FullPath,
            Project: ProjectPath.From("A/A.csproj"),
            Properties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))));

        Edges(references).ShouldBe(["Libs/Keep.csproj"]);
        run.Wildcards.ExcludeKeys.ShouldBeLessThanOrEqualTo(2);
    }
}

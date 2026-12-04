using Shouldly;
using SlnfGen.Contracts.Projects;
using SlnfGen.Domain.Projects;
using SlnfGen.Infrastructure.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Infrastructure.Tests.Projects.Evaluation;

/// <summary>
/// Checks the default cap of a wildcard end to end: a ProjectReference wildcard that matches more files than the default cap
/// (50,000) is capped with one warning and follows none of its matches, through the evaluator a default read uses, and the
/// read finishes within the bound with a folder of 50,001 files.
/// </summary>
public sealed class WildcardDefaultCapEndToEndTests : IDisposable
{
    private const int Files = 50_001;
    // The read of the 50,001 files takes about 0.3 seconds on Linux, so the bound is about 90 times that.
    private const int BoundSeconds = 30;

    private readonly TempDirectory solution = new();

    /// <summary>
    /// Removes the files that the test wrote.
    /// </summary>
    public void Dispose()
    {
        solution.Dispose();
    }

    [Fact]
    public async Task Read_WildcardMatchingMoreThanTheDefaultCap_IsCappedWithOneWarningAndFollowsNone()
    {
        // Writing so many files takes minutes on Windows (the Infrastructure project took 5m08s on the Windows runner). The
        // cap itself is tested on every platform by the expander tests, with a small cap.
        PlatformSkips.SkipOnWindows("it writes more than 10,000 files, which takes minutes on Windows");
        for (int index = 1; index <= Files; index++)
        {
            solution.WriteText($"Libs/Lib{index:D5}.csproj", string.Empty);
        }

        solution.WriteText("App/App.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <ItemGroup>\n    <ProjectReference Include=\"..\\Libs\\*.csproj\" />\n  </ItemGroup>\n</Project>\n");

        ProjectReferences? references = null;
        bool finished = await WithinBound.FinishesAsync(() => references = EvaluatedReads.Read(solution, "App/App.csproj"), BoundSeconds);

        finished.ShouldBeTrue($"the read of {Files} files did not finish within {BoundSeconds} seconds");
        UnresolvedReference finding = EvaluatedReads.Findings(references!, UnresolvedReferenceKind.WildcardLimit).ShouldHaveSingleItem();
        finding.Reason.ShouldContain("more than 50000 files");
        EvaluatedReads.Edges(references!).ShouldBeEmpty();
    }
}

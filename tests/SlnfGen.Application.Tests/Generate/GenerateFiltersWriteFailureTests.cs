using Shouldly;
using SlnfGen.Application.Tests.Support;
using SlnfGen.TestSupport;
using Xunit;

namespace SlnfGen.Application.Tests.Generate;

public sealed class GenerateFiltersWriteFailureTests
{
    private readonly GenerateTestBench bench = new();

    [Fact]
    public void Execute_WriteFails_ReturnsWriteErrorAndStopsBeforeNextFilter()
    {
        GenerateScenario.UseTwoFiltersWhereFirstWriteFails(bench, "Disk full.");

        ResultAssertions.ErrorOf(GenerateRuns.Attempt(bench)).Message.ShouldBe("Disk full.");
        GenerateRuns.WriteCount(bench).ShouldBe(1);
    }
}

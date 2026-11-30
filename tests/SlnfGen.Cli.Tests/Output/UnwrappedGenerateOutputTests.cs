using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;
using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that the generate table and the diff keep a long path on one unbroken line when the output is not a terminal.
/// </summary>
public sealed class UnwrappedGenerateOutputTests
{
    private static readonly string LongPath = "/work/" + new string('p', 300) + "/App.slnx";

    [Fact]
    public void Table_KeepsALongOutputPathOnOneLineAndStaysATable()
    {
        var host = CliTestHost.WithSubstitutes();
        FilterOutcome outcome = ReportFixtures.Outcome("backend", FilterChangeKind.New, WriteOutcome.Written, outputPath: LongPath);
        host.UseCases.Generate.Returns(Result.Success(ReportFixtures.Single(outcome)));

        CliRunResult result = host.Run("generate");

        result.Output.ShouldContain("│");
        OutputAssertions.ShouldHaveLineContaining(result.Output, LongPath);
    }

    [Fact]
    public void Diff_KeepsALongProjectPathOnOneLine()
    {
        var host = CliTestHost.WithSubstitutes();
        FilterOutcome outcome = ReportFixtures.Outcome("backend", FilterChangeKind.Changed, WriteOutcome.Written, added: [LongPath]);
        host.UseCases.Generate.Returns(Result.Success(ReportFixtures.Single(outcome)));

        CliRunResult result = host.Run("generate", "--diff");

        OutputAssertions.ShouldHaveLineContaining(result.Output, "+ " + LongPath);
    }
}

using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Filters;
using SlnfGen.Domain.Filters;
using SlnfGen.Domain.Results;

using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that text output carries no ANSI control characters when the console is not interactive.
/// </summary>
public sealed class TextMarkupTests
{
    [Fact]
    public void TextOutput_WithANonInteractiveConsole_ContainsNoAnsiControlCharacters()
    {
        var host = CliTestHost.WithSubstitutes();
        host.UseCases.Generate.Returns(Result.Success(ReportFixtures.Single(
            ReportFixtures.Outcome("backend", FilterChangeKind.New, WriteOutcome.Written))));

        CliRunResult result = host.Run("generate");

        result.Output.ShouldNotContain("\u001b");
        result.Output.ShouldContain("backend");
    }
}

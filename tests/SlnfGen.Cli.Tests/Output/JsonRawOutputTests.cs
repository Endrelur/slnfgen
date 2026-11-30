using Shouldly;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Generate;
using SlnfGen.Domain.Filters;

using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that JSON output reaches standard output as written: a console narrower than the document must not wrap it.
/// </summary>
public sealed class JsonRawOutputTests
{
    private static readonly string LongPath = "src/" + new string('w', 390) + "/Wide.csproj";

    [Fact]
    public void Json_AtANarrowConsoleWidth_IsNotWrapped()
    {
        var host = CliTestHost.WithSubstitutes();
        host.Console.Width(40);
        host.UseCases.Generate.Returns(ReportFixtures.SuccessAddingProject(LongPath));

        CliRunResult result = host.Run("generate", "--format", "json");

        result.ExitCode.ShouldBe(0);
        host.RawOutput.Text.ShouldContain(LongPath);
    }

    private static GenerationReport WideReport()
    {
        return ReportFixtures.Single(ReportFixtures.Outcome("wide", FilterChangeKind.Changed, written: null, added: [LongPath]));
    }
}

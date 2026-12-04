using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Doctor;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Cli.Timing;
using SlnfGen.Contracts.Doctor;
using SlnfGen.Domain.Findings;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks that a finding message from a file name, with a line feed or a carriage return in it, prints as visible escapes in the
/// doctor report and never starts a line of its own.
/// </summary>
public sealed class DoctorEscapeSinkTests
{
    private static readonly RenderOptions Plain = new(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

    [Fact]
    public void FindingMessage_NewlineAndCarriageReturn_PrintAsVisibleEscapesAndStartNoLine()
    {
        using TestConsole console = new();
        const string message = "found x\nINJECTED line\rCARRIAGE";
        var report = new DoctorReport([new Finding("CFG001", Severity.Warning, message, Hint: null)]);

        new TextDoctorReportRenderer(console, new RunTimings()).Render(report, Plain);

        console.Output.ShouldContain("found x\\nINJECTED line\\rCARRIAGE");
        console.Output.ShouldNotStartALine("INJECTED");
        console.Output.ShouldNotStartALine("CARRIAGE");
    }
}

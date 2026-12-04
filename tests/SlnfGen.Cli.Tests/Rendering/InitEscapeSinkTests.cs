using Shouldly;
using SlnfGen.Cli.Rendering;
using SlnfGen.Cli.Rendering.Init;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Contracts.Init;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks that the path of the created configuration file, with a line feed or a carriage return in it, prints as visible escapes
/// and never starts a line of its own.
/// </summary>
public sealed class InitEscapeSinkTests
{
    [Fact]
    public void CreatedConfigPath_NewlineAndCarriageReturn_PrintAsVisibleEscapesAndStartNoLine()
    {
        using TestConsole console = new();
        var renderer = new TextInitReportRenderer(console);
        var options = new RenderOptions(Verbose: false, Quiet: false, ShowDiff: false, CheckOnly: false);

        renderer.Render(new InitResult("slnfgen\nINJECTED\rCARRIAGE.json", "App.slnx"), options);

        console.Output.ShouldContain("Created slnfgen\\nINJECTED\\rCARRIAGE.json");
        console.Output.ShouldNotStartALine("INJECTED");
        console.Output.ShouldNotStartALine("CARRIAGE");
    }
}

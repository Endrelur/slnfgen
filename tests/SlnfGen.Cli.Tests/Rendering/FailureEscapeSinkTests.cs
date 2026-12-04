using Shouldly;
using SlnfGen.Cli.Rendering.Failure;
using SlnfGen.Cli.Tests.Support;
using SlnfGen.Domain.Results;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Rendering;

/// <summary>
/// Checks that the path of an error, with a line feed or a carriage return in it, prints as visible escapes and never starts a
/// line of its own.
/// </summary>
public sealed class FailureEscapeSinkTests
{
    [Fact]
    public void ErrorPath_NewlineAndCarriageReturn_PrintAsVisibleEscapesAndStartNoLine()
    {
        using TestConsole console = new();
        var renderer = new TextFailureRenderer(console);

        renderer.Render(new Error(ErrorCode.ConfigInvalid, "The configuration file is not valid.", Path: "cfg\nINJECTED\rCARRIAGE.json"));

        console.Output.ShouldContain("Path: cfg\\nINJECTED\\rCARRIAGE.json");
        console.Output.ShouldNotStartALine("INJECTED");
        console.Output.ShouldNotStartALine("CARRIAGE");
    }
}

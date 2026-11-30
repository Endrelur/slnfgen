using Shouldly;
using SlnfGen.Cli.Composition;
using Spectre.Console.Testing;
using Xunit;

namespace SlnfGen.Cli.Tests.Composition;

/// <summary>
/// Checks the width policy of the text console: a console that is not an interactive ANSI terminal is widened so that nothing
/// wraps, and an interactive terminal keeps the width the terminal reports.
/// </summary>
public sealed class ConsoleProfileTests
{
    [Fact]
    public void Prepare_WithANonInteractiveConsole_WidensTheProfile()
    {
        using TestConsole console = new();

        Spectre.Console.IAnsiConsole prepared = ConsoleProfile.Prepare(console);

        prepared.ShouldBeSameAs(console);
        console.Profile.Width.ShouldBe(ConsoleProfile.UnwrappedWidth);
    }

    [Fact]
    public void Prepare_WithAnInteractiveAnsiTerminal_KeepsItsWidth()
    {
        using TestConsole console = new();
        console.Interactive();
        console.EmitAnsiSequences();
        console.Width(120);

        ConsoleProfile.Prepare(console);

        console.Profile.Width.ShouldBe(120);
    }

    [Fact]
    public void Prepare_WithAnInteractiveTerminalWithoutAnsi_WidensTheProfile()
    {
        using TestConsole console = new();
        console.Interactive();
        bool ansiSupported = false;
        console.SupportsAnsi(ansiSupported);
        console.Width(120);

        ConsoleProfile.Prepare(console);

        console.Profile.Width.ShouldBe(ConsoleProfile.UnwrappedWidth);
    }

    [Fact]
    public void UnwrappedWidth_IsWideEnoughForAPathOf300Characters()
    {
        ConsoleProfile.UnwrappedWidth.ShouldBeGreaterThanOrEqualTo(300);
    }
}

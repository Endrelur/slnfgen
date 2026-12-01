using Shouldly;
using SlnfGen.Cli.Rendering.Text;
using Spectre.Console;
using Xunit;

namespace SlnfGen.Cli.Tests.Output;

/// <summary>
/// Checks that text output never carries a terminal control character from a file name, a path or a message, and that
/// markup characters still print as written. The checks read the text back through Spectre's markup parser, so they test
/// what the console would print, not the escaped markup.
/// </summary>
public sealed class TerminalControlTextTests
{
    [Fact]
    public void Escape_EscapeAndBellInAPath_PrintAsQuestionMarks()
    {
        string printed = Markup.Remove(TextFormatting.Escape("a\u001b]52;c;x\u0007b"));

        printed.ShouldBe("a?]52;c;x?b");
    }

    [Fact]
    public void Escape_ClearScreenSequence_PrintsWithoutTheEscape()
    {
        string printed = Markup.Remove(TextFormatting.Escape("name\u001b[2Jend"));

        printed.ShouldBe("name?[2Jend");
    }

    [Fact]
    public void Escape_DeleteCharacter_IsReplaced()
    {
        Markup.Remove(TextFormatting.Escape("a\u007fb")).ShouldBe("a?b");
    }

    [Fact]
    public void Escape_TabAndNewline_AreKept()
    {
        Markup.Remove(TextFormatting.Escape("a\tb\nc")).ShouldBe("a\tb\nc");
    }

    [Fact]
    public void Escape_MarkupCharacters_PrintAsWritten()
    {
        string printed = Markup.Remove(TextFormatting.Escape("[red]x[/] [link=https://e/x]y[/]"));

        printed.ShouldBe("[red]x[/] [link=https://e/x]y[/]");
    }
}

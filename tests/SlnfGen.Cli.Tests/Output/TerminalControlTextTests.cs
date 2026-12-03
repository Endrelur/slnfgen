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
    public void FindingLines_NewlineAndCarriageReturnInAFileName_PrintAsVisibleEscapes()
    {
        // Security review F5: a matched file named "evil\nGEN000 error: fake\r.props" must not start a line of its own in the
        // text output, where a CI log would read it as a finding.
        const string name = "Imported file 'imp/evil\nGEN000 error: fake\r.props' could not be read";
        var finding = new SlnfGen.Domain.Findings.Finding(Id: "GEN006", Severity: SlnfGen.Domain.Findings.Severity.Warning, Message: name, Hint: "hint\nGEN000 error: fake");

        string[] printed = [Markup.Remove(FindingText.Line(finding)), Markup.Remove(FindingText.DetailLine(name)), Markup.Remove(FindingText.HintLine(finding.Hint!))];

        printed.ShouldAllBe(line => !line.Contains('\n') && !line.Contains('\r'));
        printed[0].ShouldContain("imp/evil\\nGEN000 error: fake\\r.props");
    }

    [Fact]
    public void EscapeLine_NewlineAndCarriageReturn_PrintAsVisibleEscapes()
    {
        Markup.Remove(TextFormatting.EscapeLine("a\nb\rc\td\u001be")).ShouldBe("a\\nb\\rc\td?e");
    }

    [Fact]
    public void Escape_MarkupCharacters_PrintAsWritten()
    {
        string printed = Markup.Remove(TextFormatting.Escape("[red]x[/] [link=https://e/x]y[/]"));

        printed.ShouldBe("[red]x[/] [link=https://e/x]y[/]");
    }
}

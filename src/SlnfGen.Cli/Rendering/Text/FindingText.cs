using SlnfGen.Domain.Findings;
using Spectre.Console;

namespace SlnfGen.Cli.Rendering.Text;

/// <summary>
/// Formats findings as console markup, so that the identifier and severity are readable with and without colour.
/// </summary>
internal static class FindingText
{
    /// <summary>
    /// Formats the line that names a finding: its identifier and severity first, then the message.
    /// </summary>
    /// <param name="finding">The finding to format.</param>
    /// <returns>The console markup of the line.</returns>
    public static string Line(Finding finding)
    {
        string styled = FormattableString.Invariant($"{finding.Id} {SeverityWord(finding.Severity)}");
        return $"{Styled(finding.Severity, styled)}: {Markup.Escape(finding.Message)}";
    }

    /// <summary>
    /// Formats the hint line that follows a finding, when the finding has one.
    /// </summary>
    /// <param name="hint">The hint to show.</param>
    /// <returns>The console markup of the hint line.</returns>
    public static string HintLine(string hint)
    {
        return $"[dim]    Hint: {Markup.Escape(hint)}[/]";
    }

    private static string SeverityWord(Severity severity)
    {
        return severity switch
        {
            Severity.Error => "error",
            Severity.Warning => "warning",
            _ => "info",
        };
    }

    private static string Styled(Severity severity, string text)
    {
        return severity switch
        {
            Severity.Error => $"[red]{text}[/]",
            Severity.Warning => $"[yellow]{text}[/]",
            _ => $"[dim]{text}[/]",
        };
    }
}

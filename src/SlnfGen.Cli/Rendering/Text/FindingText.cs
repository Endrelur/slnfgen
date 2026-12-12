using SlnfGen.Domain.Findings;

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
        return $"{Styled(finding.Severity, styled)}: {TextFormatting.EscapeLine(finding.Message)}";
    }

    /// <summary>
    /// Formats one detail line under a summary finding, shown at verbose output.
    /// </summary>
    /// <param name="detail">The detail to show.</param>
    /// <returns>The console markup of the detail line.</returns>
    public static string DetailLine(string detail)
    {
        return $"[dim]      {TextFormatting.EscapeLine(detail)}[/]";
    }

    /// <summary>
    /// Formats the hint line that follows a finding, when the finding has one.
    /// </summary>
    /// <param name="hint">The hint to show.</param>
    /// <returns>The console markup of the hint line.</returns>
    public static string HintLine(string hint)
    {
        return $"[dim]    Hint: {TextFormatting.EscapeLine(hint)}[/]";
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

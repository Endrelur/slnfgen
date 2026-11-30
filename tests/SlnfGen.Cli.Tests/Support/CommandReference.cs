using SlnfGen.Infrastructure.Tests.Support;
using System.Text.RegularExpressions;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Compares the options that the command help shows with the section of docs/commands.md that describes the command.
/// </summary>
internal static class CommandReference
{
    private const string ReferenceFileName = "commands.md";
    private const string SectionPrefix = "## ";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(value: 5);
    private static readonly Regex LongOption = new(@"--[a-z][a-z-]*[a-z]", RegexOptions.CultureInvariant, RegexTimeout);
    private static readonly Regex ShortOption = new(
        @"^\s+(?<option>-[a-zA-Z])[,\s]",
        RegexOptions.Multiline | RegexOptions.CultureInvariant,
        RegexTimeout);

    /// <summary>
    /// Reads the command reference.
    /// </summary>
    /// <returns>The text of docs/commands.md.</returns>
    public static string Text()
    {
        return File.ReadAllText(RepositoryFiles.PathOf("docs", ReferenceFileName));
    }

    /// <summary>
    /// Finds the section of the reference that describes a command: from its level-two heading to the next level-two
    /// heading.
    /// </summary>
    /// <param name="reference">The text of the command reference.</param>
    /// <param name="command">The command name, which is the heading text.</param>
    /// <returns>The section text, or null when the reference has no heading for the command.</returns>
    public static string? SectionFor(string reference, string command)
    {
        string heading = SectionPrefix + command;
        string[] lines = reference.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        int start = Array.FindIndex(lines, line => string.Equals(line, heading, StringComparison.Ordinal));
        if (start < 0)
        {
            return null;
        }

        int end = Array.FindIndex(lines, start + 1, line => line.StartsWith(SectionPrefix, StringComparison.Ordinal));
        int count = (end < 0 ? lines.Length : end) - start;
        return string.Join('\n', lines.Skip(start).Take(count));
    }

    /// <summary>
    /// Lists the long options that the help shows but the section does not contain.
    /// </summary>
    /// <param name="help">The help text of a command.</param>
    /// <param name="section">The section of the reference that describes the command.</param>
    /// <returns>The missing options, such as <c>--dry-run</c>.</returns>
    public static List<string> MissingLongOptions(string help, string section)
    {
        return LongOption.Matches(help)
            .Select(match => match.Value)
            .Distinct(StringComparer.Ordinal)
            .Where(option => !section.Contains(option, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Lists the short options that the help shows but the section does not contain as a separate token.
    /// </summary>
    /// <param name="help">The help text of a command.</param>
    /// <param name="section">The section of the reference that describes the command.</param>
    /// <returns>The missing options, such as <c>-s</c>.</returns>
    public static List<string> MissingShortOptions(string help, string section)
    {
        return ShortOption.Matches(help)
            .Select(match => match.Groups["option"].Value)
            .Distinct(StringComparer.Ordinal)
            .Where(option => !ContainsToken(section, option))
            .ToList();
    }

    private static bool ContainsToken(string text, string token)
    {
        string pattern = $@"(?<![\w-]){Regex.Escape(token)}(?![\w-])";
        return Regex.IsMatch(text, pattern, RegexOptions.CultureInvariant, RegexTimeout);
    }
}

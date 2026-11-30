using SlnfGen.Infrastructure.Tests.Support;
using System.Text.RegularExpressions;

namespace SlnfGen.Cli.Tests.Support;

/// <summary>
/// Compares the options that the command help shows with the command reference in docs/commands.md.
/// </summary>
internal static class CommandReference
{
    private const string ReferenceFileName = "commands.md";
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
    /// Lists the long options that the help shows but the reference does not contain.
    /// </summary>
    /// <param name="help">The help text of a command.</param>
    /// <param name="reference">The text of the command reference.</param>
    /// <returns>The missing options, such as <c>--dry-run</c>.</returns>
    public static List<string> MissingLongOptions(string help, string reference)
    {
        return LongOption.Matches(help)
            .Select(match => match.Value)
            .Distinct(StringComparer.Ordinal)
            .Where(option => !reference.Contains(option, StringComparison.Ordinal))
            .ToList();
    }

    /// <summary>
    /// Lists the short options that the help shows but the reference does not contain as a separate token.
    /// </summary>
    /// <param name="help">The help text of a command.</param>
    /// <param name="reference">The text of the command reference.</param>
    /// <returns>The missing options, such as <c>-s</c>.</returns>
    public static List<string> MissingShortOptions(string help, string reference)
    {
        return ShortOption.Matches(help)
            .Select(match => match.Groups["option"].Value)
            .Distinct(StringComparer.Ordinal)
            .Where(option => !ContainsToken(reference, option))
            .ToList();
    }

    /// <summary>
    /// Checks whether the reference has a heading for the command.
    /// </summary>
    /// <param name="reference">The text of the command reference.</param>
    /// <param name="command">The command name.</param>
    /// <returns>True when a line of the reference is the heading for the command.</returns>
    public static bool HasSectionFor(string reference, string command)
    {
        string heading = $"## {command}";
        return reference.Split('\n')
            .Select(line => line.TrimEnd('\r'))
            .Any(line => string.Equals(line, heading, StringComparison.Ordinal));
    }

    private static bool ContainsToken(string text, string token)
    {
        string pattern = $@"(?<![\w-]){Regex.Escape(token)}(?![\w-])";
        return Regex.IsMatch(text, pattern, RegexOptions.CultureInvariant, RegexTimeout);
    }
}

using System.Text;
using System.Text.RegularExpressions;

namespace SlnfGen.Infrastructure.Tests.Support;

/// <summary>
/// Reads the parts of a Markdown document that the documentation tests need: the configuration examples, the link
/// targets, and the anchors that the headings generate.
/// </summary>
internal static class MarkdownText
{
    private const string Fence = "```";
    private const string ConfigExampleInfo = "json slnfgen-config";
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(value: 5);
    private static readonly Regex MarkdownLink = new(@"\]\((?<target>[^)\s]+)\)", RegexOptions.CultureInvariant, RegexTimeout);

    /// <summary>
    /// Reads the JSON of every fenced block tagged as a configuration example.
    /// </summary>
    /// <param name="markdown">The text of a document.</param>
    /// <returns>The JSON text of each example, in document order.</returns>
    public static IReadOnlyList<string> ConfigExamples(string markdown)
    {
        List<string> examples = [];
        StringBuilder? current = null;
        foreach (string line in markdown.Split('\n'))
        {
            string trimmed = line.Trim();
            if (current is null && string.Equals(trimmed, Fence + ConfigExampleInfo, StringComparison.Ordinal))
            {
                current = new StringBuilder();
            }
            else if (current is not null && string.Equals(trimmed, Fence, StringComparison.Ordinal))
            {
                examples.Add(current.ToString());
                current = null;
            }
            else
            {
                current?.AppendLine(line);
            }
        }

        return examples;
    }

    /// <summary>
    /// Lists the relative link targets of a document, outside fenced code blocks, without web and mail links.
    /// </summary>
    /// <param name="markdown">The text of a document.</param>
    /// <returns>Each relative target, such as <c>commands.md#exit-codes</c>.</returns>
    public static IReadOnlyList<string> RelativeLinkTargets(string markdown)
    {
        string prose = WithoutFencedBlocks(markdown);
        return MarkdownLink.Matches(prose)
            .Select(match => match.Groups["target"].Value)
            .Where(target => !IsExternal(target))
            .ToList();
    }

    /// <summary>
    /// Computes the anchor that GitHub generates for each heading, so that a link with a fragment can be checked.
    /// </summary>
    /// <param name="markdown">The text of a document.</param>
    /// <returns>The anchors of the headings of the document.</returns>
    public static IReadOnlySet<string> HeadingAnchors(string markdown)
    {
        HashSet<string> anchors = new(StringComparer.Ordinal);
        foreach (string line in WithoutFencedBlocks(markdown).Split('\n'))
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith('#'))
            {
                anchors.Add(AnchorOf(trimmed.TrimStart('#')));
            }
        }

        return anchors;
    }

    private static string WithoutFencedBlocks(string markdown)
    {
        StringBuilder prose = new();
        bool insideFence = false;
        foreach (string line in markdown.Split('\n'))
        {
            if (line.TrimStart().StartsWith(Fence, StringComparison.Ordinal))
            {
                insideFence = !insideFence;
                continue;
            }

            if (!insideFence)
            {
                prose.AppendLine(line);
            }
        }

        return prose.ToString();
    }

    private static bool IsExternal(string target)
    {
        return target.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || target.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
    }

    private static string AnchorOf(string headingText)
    {
        StringBuilder anchor = new();
        foreach (char character in headingText.Trim())
        {
            if (char.IsLetterOrDigit(character) || character is '-' or '_')
            {
                anchor.Append(char.ToLowerInvariant(character));
            }
            else if (character == ' ')
            {
                anchor.Append('-');
            }
        }

        return anchor.ToString();
    }
}

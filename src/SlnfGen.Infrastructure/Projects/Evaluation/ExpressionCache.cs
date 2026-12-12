using System.Collections.Concurrent;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Holds the parsed form of each value and condition text of a run, so that a text that many files or projects share is
/// parsed once, and a text that is never evaluated is never parsed.
/// </summary>
internal sealed class ExpressionCache
{
    private readonly ConcurrentDictionary<string, Template> templates = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ParsedCondition> conditions = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the parsed form of a value text.
    /// </summary>
    /// <param name="text">The text, trimmed as the parser stores it.</param>
    /// <returns>The template.</returns>
    public Template Template(string text)
    {
        if (templates.TryGetValue(text, out Template? known))
        {
            return known;
        }

        return templates.GetOrAdd(text, TemplateParser.Parse(text));
    }

    /// <summary>
    /// Gets the parsed form of a condition text.
    /// </summary>
    /// <param name="text">The condition text, or null when the element has none.</param>
    /// <returns>The condition, or null when there is none.</returns>
    public ConditionNode? Condition(string? text)
    {
        return Parsed(text)?.Node;
    }

    /// <summary>
    /// Gets the parsed form of a condition text with the names that it reads.
    /// </summary>
    /// <param name="text">The condition text, or null when the element has none.</param>
    /// <returns>The condition, or null when there is none.</returns>
    public ParsedCondition? Parsed(string? text)
    {
        if (text is null)
        {
            return null;
        }

        if (conditions.TryGetValue(text, out ParsedCondition? known))
        {
            return known;
        }

        return conditions.GetOrAdd(text, new ParsedCondition(ConditionParser.Parse(text)));
    }
}

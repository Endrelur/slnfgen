namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Lists the properties that a condition reads, from the text of the condition, so that the evidence of an undecided condition
/// can name them.
/// </summary>
internal static class ConditionNames
{
    /// <summary>
    /// Gets the names of the properties that a condition reads, sorted and without repeats. A property call such as
    /// <c>$([MSBuild]::Foo())</c> reads no property and is not listed.
    /// </summary>
    /// <param name="condition">The text of the condition, or null when the element has none.</param>
    /// <returns>The sorted names.</returns>
    public static IReadOnlyList<string> Of(string? condition)
    {
        if (string.IsNullOrEmpty(condition))
        {
            return [];
        }

        SortedSet<string> names = new(StringComparer.Ordinal);
        int index = condition.IndexOf("$(", StringComparison.Ordinal);
        while (index >= 0)
        {
            int start = index + 2;
            int end = start;
            while (end < condition.Length && (char.IsLetterOrDigit(condition[end]) || condition[end] == '_'))
            {
                end++;
            }

            bool isName = end > start && (end == condition.Length || condition[end] is ')' or '.');
            if (isName)
            {
                names.Add(condition[start..end]);
            }

            index = condition.IndexOf("$(", end, StringComparison.Ordinal);
        }

        return [.. names];
    }
}

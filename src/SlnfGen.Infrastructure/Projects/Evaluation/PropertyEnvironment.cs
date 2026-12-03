namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The properties of one project as the evaluator knows them so far. A later assignment replaces an earlier one, and a value
/// that the configuration sets is never replaced, because the configuration wins over every file.
/// </summary>
/// <param name="configuredProperties">The properties that the configuration sets. They win over every assignment.</param>
/// <param name="keepsMarks">True when the evaluation records, for each value that read an undefined property, its text with
/// each undefined part marked, so that the framework entries that depend on an undefined property can be left out.</param>
internal sealed class PropertyEnvironment(IReadOnlyDictionary<string, string> configuredProperties, bool keepsMarks = false)
{
    /// <summary>
    /// The character that stands for an undefined property in a marked text. XML 1.0 does not allow it in a document, so it
    /// cannot come from a file.
    /// </summary>
    public const char UndefinedMark = '\u0000';

    private readonly Dictionary<string, ValueOutcome> values = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string>? marked;

    /// <summary>
    /// Gets whether the evaluation records the marked texts.
    /// </summary>
    public bool KeepsMarks => keepsMarks;

    /// <summary>
    /// Looks up a property. A configured value comes first.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <param name="value">The value when the property is defined.</param>
    /// <returns>True when the property is defined.</returns>
    public bool TryGet(string name, out ValueOutcome value)
    {
        if (configuredProperties.TryGetValue(name, out string? configured))
        {
            value = ValueOutcome.Known(configured);
            return true;
        }

        return values.TryGetValue(name, out value);
    }

    /// <summary>
    /// Assigns a property in document order. An assignment to a configured property is ignored.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, which may be unknown.</param>
    public void Assign(string name, ValueOutcome value)
    {
        if (!configuredProperties.ContainsKey(name))
        {
            values[name] = value;
            marked?.Remove(name);
        }
    }

    /// <summary>
    /// Records the marked text of the value just assigned to a property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="text">The text of the value with each undefined part marked.</param>
    public void Mark(string name, string text)
    {
        if (keepsMarks && !configuredProperties.ContainsKey(name))
        {
            marked ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            marked[name] = text;
        }
    }

    /// <summary>
    /// Gets the marked text of a property, when its value read an undefined property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="text">The marked text.</param>
    /// <returns>True when the value has a marked text.</returns>
    public bool TryGetMarked(string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? text)
    {
        text = null;
        return marked is not null && marked.TryGetValue(name, out text);
    }
}

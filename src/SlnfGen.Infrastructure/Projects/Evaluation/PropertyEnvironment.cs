namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The properties of one project as the evaluator knows them so far. A later assignment replaces an earlier one, and a value
/// that the configuration sets is never replaced, because the configuration wins over every file.
/// </summary>
/// <param name="configuredProperties">The properties that the configuration sets. They win over every assignment.</param>
internal sealed class PropertyEnvironment(IReadOnlyDictionary<string, string> configuredProperties)
{
    private readonly Dictionary<string, ValueOutcome> values = new(StringComparer.OrdinalIgnoreCase);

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
        }
    }
}

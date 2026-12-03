namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The properties of one project as the evaluator knows them so far. A later assignment replaces an earlier one, and a value
/// that the configuration sets is never replaced, because the configuration wins over every file. The environment of another
/// operating system, in an evaluation that the systems share, holds only the values that differ from the shared environment.
/// </summary>
/// <param name="configuredProperties">The properties that the configuration sets. They win over every assignment.</param>
/// <param name="keepsMarks">True when the evaluation records, for each value that read an undefined property, its text with
/// each undefined part marked, so that the framework entries that depend on an undefined property can be left out.</param>
/// <param name="shared">The environment of the first operating system, which this one differs from only in the values that
/// it overrides, or null for the environment of an evaluation.</param>
/// <param name="system">The operating system of another system's environment, which replaces the one in the configured
/// properties, or null.</param>
internal sealed class PropertyEnvironment(
    IReadOnlyDictionary<string, string> configuredProperties,
    bool keepsMarks = false,
    PropertyEnvironment? shared = null,
    string? system = null)
{
    /// <summary>
    /// The character that stands for an undefined property in a marked text. XML 1.0 does not allow it in a document, so it
    /// cannot come from a file.
    /// </summary>
    public const char UndefinedMark = '\u0000';

    private readonly Dictionary<string, ValueOutcome> values = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string>? marked;
    private HashSet<string>? overridden;

    /// <summary>
    /// Gets whether the evaluation records the marked texts.
    /// </summary>
    public bool KeepsMarks => keepsMarks;

    /// <summary>
    /// Gets or sets the environments of the other operating systems, which learn of each assignment, or null when the
    /// evaluation does not share its systems.
    /// </summary>
    public SystemViews? Views
    {
        get;
        set;
    }

    /// <summary>
    /// Looks up a property. A configured value comes first.
    /// </summary>
    /// <param name="name">The property name, without case sensitivity.</param>
    /// <param name="value">The value when the property is defined.</param>
    /// <returns>True when the property is defined.</returns>
    public bool TryGet(string name, out ValueOutcome value)
    {
        if (TryGetConfigured(name, out string? configured))
        {
            value = ValueOutcome.Known(configured);
            return true;
        }

        if (shared is not null && !Overrides(name))
        {
            return shared.values.TryGetValue(name, out value);
        }

        return values.TryGetValue(name, out value);
    }

    /// <summary>
    /// Tells whether the configuration sets a property, so that no file can assign it.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the property is configured.</returns>
    public bool IsConfigured(string name)
    {
        return TryGetConfigured(name, out _);
    }

    /// <summary>
    /// Assigns a property in document order. An assignment to a configured property is ignored.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, which may be unknown.</param>
    public void Assign(string name, ValueOutcome value)
    {
        if (!IsConfigured(name))
        {
            values[name] = value;
            marked?.Remove(name);
            Views?.Assigned(name);
        }
    }

    /// <summary>
    /// Records the marked text of the value just assigned to a property.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="text">The text of the value with each undefined part marked.</param>
    public void Mark(string name, string text)
    {
        if (keepsMarks && !IsConfigured(name))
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
        if (shared is not null && !Overrides(name))
        {
            return shared.TryGetMarked(name, out text);
        }

        text = null;
        return marked is not null && marked.TryGetValue(name, out text);
    }

    /// <summary>
    /// Gives a property of the environment of another operating system its own value, which differs from the shared one.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <param name="value">The value, or null when the property is not defined under this system.</param>
    /// <param name="markedText">The marked text of the value, or null when it has none.</param>
    public void Override(string name, ValueOutcome? value, string? markedText)
    {
        overridden ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        overridden.Add(name);
        if (value is { } defined)
        {
            values[name] = defined;
        }
        else
        {
            values.Remove(name);
        }

        if (markedText is null)
        {
            marked?.Remove(name);
            return;
        }

        marked ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        marked[name] = markedText;
    }

    /// <summary>
    /// Makes a property of the environment of another operating system read the shared value again.
    /// </summary>
    /// <param name="name">The property name.</param>
    public void Restore(string name)
    {
        if (overridden is not null && overridden.Remove(name))
        {
            values.Remove(name);
            marked?.Remove(name);
        }
    }

    private bool TryGetConfigured(string name, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? value)
    {
        if (system is not null && name.Equals(DimensionValues.OperatingSystemProperty, StringComparison.OrdinalIgnoreCase))
        {
            value = system;
            return true;
        }

        return configuredProperties.TryGetValue(name, out value);
    }

    private bool Overrides(string name)
    {
        return overridden is not null && overridden.Contains(name);
    }
}

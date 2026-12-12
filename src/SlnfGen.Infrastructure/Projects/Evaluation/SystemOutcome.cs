namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The value of a property under one operating system after a statement: whether it is defined, its value and its marked text.
/// </summary>
/// <param name="Defined">True when the property is defined.</param>
/// <param name="Value">The value, when the property is defined.</param>
/// <param name="Marked">The marked text of the value, or null when it has none.</param>
internal readonly record struct SystemOutcome(bool Defined, ValueOutcome Value, string? Marked)
{
    /// <summary>
    /// Reads the current value of a property in an environment.
    /// </summary>
    /// <param name="environment">The environment.</param>
    /// <param name="name">The property name.</param>
    /// <returns>The value.</returns>
    public static SystemOutcome Of(PropertyEnvironment environment, string name)
    {
        bool defined = environment.TryGet(name, out ValueOutcome value);
        string? marked = environment.TryGetMarked(name, out string? text) ? text : null;
        return new SystemOutcome(defined, value, marked);
    }
}

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The names of the global properties of an evaluation, without their values. A definition in a file cannot change a global
/// property, so relevance leaves these names out, and two evaluations with the same names share the relevance of a chain.
/// </summary>
/// <param name="names">The names of the global properties.</param>
internal sealed class GlobalNames(IEnumerable<string> names) : IEquatable<GlobalNames>
{
    private readonly HashSet<string> set = new(names, StringComparer.OrdinalIgnoreCase);
    private readonly string key = KeyOf(names);

    /// <summary>
    /// Gets the names of a set of global properties.
    /// </summary>
    /// <param name="properties">The global properties, such as the configured ones.</param>
    /// <returns>The names.</returns>
    public static GlobalNames Of(IReadOnlyDictionary<string, string> properties)
    {
        return new GlobalNames(properties.Keys);
    }

    /// <summary>
    /// Tells whether a name is global.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the name is a global property.</returns>
    public bool Contains(string name)
    {
        return set.Contains(name);
    }

    /// <summary>
    /// Tells whether two sets hold the same names, without case sensitivity.
    /// </summary>
    /// <param name="other">The other set.</param>
    /// <returns>True when the names are the same.</returns>
    public bool Equals(GlobalNames? other)
    {
        return other is not null && string.Equals(key, other.key, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj)
    {
        return Equals(obj as GlobalNames);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return StringComparer.Ordinal.GetHashCode(key);
    }

    private static string KeyOf(IEnumerable<string> names)
    {
        string[] sorted = [.. names.Select(name => name.ToUpperInvariant()).Distinct(StringComparer.Ordinal)];
        Array.Sort(sorted, StringComparer.Ordinal);
        return string.Join(';', sorted);
    }
}

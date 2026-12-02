namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The work list of a relevance closure: each name added for the first time is queued once, so that the definitions of the
/// name are visited once. A reserved name and a configured name are left out, because no definition in a file can change their
/// value.
/// </summary>
/// <param name="known">The names that are relevant before the closure starts; they are neither added nor queued.</param>
/// <param name="configured">The properties that the configuration sets.</param>
internal sealed class NameClosure(RelevantNames? known, IReadOnlyDictionary<string, string> configured) : IPropertyNameSet
{
    private const string FrameworkProperty = "TargetFramework";
    private const string FrameworksProperty = "TargetFrameworks";
    private const string IdentifierProperty = "TargetFrameworkIdentifier";
    private const string VersionProperty = "TargetFrameworkVersion";

    private readonly HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> pending = new();

    /// <summary>
    /// Gets the names that the closure added.
    /// </summary>
    public IReadOnlySet<string> Added => added;

    /// <summary>
    /// Tells whether a name is relevant: known before, or added.
    /// </summary>
    /// <param name="name">The property name.</param>
    /// <returns>True when the name is relevant.</returns>
    public bool Contains(string name)
    {
        return added.Contains(name) || (known is not null && known.Contains(name));
    }

    /// <summary>
    /// Adds names.
    /// </summary>
    /// <param name="names">The names that a relevant statement reads.</param>
    public void AddAll(IReadOnlyList<string> names)
    {
        foreach (string name in names)
        {
            Add(name);
        }
    }

    /// <summary>
    /// Adds a name, and queues it when its definitions have to be visited.
    /// </summary>
    /// <param name="name">The property name.</param>
    public void Add(string name)
    {
        if (Contains(name) || ReservedProperties.IsReserved(name) || configured.ContainsKey(name))
        {
            return;
        }

        added.Add(name);
        pending.Enqueue(name);
        if (string.Equals(name, IdentifierProperty, StringComparison.OrdinalIgnoreCase)
            || string.Equals(name, VersionProperty, StringComparison.OrdinalIgnoreCase))
        {
            // The identifier and the version are derived from the framework, and kept when already set.
            Add(FrameworkProperty);
            Add(FrameworksProperty);
            Add(IdentifierProperty);
        }
    }

    /// <summary>
    /// Takes the next queued name.
    /// </summary>
    /// <param name="name">The name, when there is one.</param>
    /// <returns>True when a name was taken.</returns>
    public bool TryTake(out string name)
    {
        return pending.TryDequeue(out name!);
    }
}

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The work list of a relevance closure: each name added for the first time is queued once, so that the definitions of the
/// name are visited once. A reserved name and a configured name are left out, because no definition in a file can change their
/// value.
/// </summary>
/// <param name="known">The names that are relevant before the closure starts; they are neither added nor queued.</param>
/// <param name="globals">The names of the global properties, which no file can change.</param>
internal sealed class NameClosure(RelevantNames? known, GlobalNames globals) : IPropertyNameSet
{
    private const string FrameworkProperty = "TargetFramework";
    private const string FrameworksProperty = "TargetFrameworks";
    private const string IdentifierProperty = "TargetFrameworkIdentifier";
    private const string VersionProperty = "TargetFrameworkVersion";

    private readonly HashSet<string> added = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> pending = new();
    private HashSet<string>? addedLists;

    /// <summary>
    /// Gets the names that the closure added.
    /// </summary>
    public IReadOnlySet<string> Added => added;

    /// <inheritdoc/>
    public bool HasItemLists => addedLists is not null || (known is not null && known.HasItemLists);

    /// <inheritdoc/>
    public bool ContainsList(string itemName)
    {
        return (addedLists is not null && addedLists.Contains(itemName)) || (known is not null && known.ContainsList(itemName));
    }

    /// <inheritdoc/>
    public bool ContainsAnyList(IReadOnlySet<string> itemNames)
    {
        if (addedLists is not null)
        {
            foreach (string list in addedLists)
            {
                if (itemNames.Contains(list))
                {
                    return true;
                }
            }
        }

        return known is not null && known.ContainsAnyList(itemNames);
    }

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
        if (Contains(name) || ReservedProperties.IsReserved(name) || globals.Contains(name))
        {
            return;
        }

        added.Add(name);
        pending.Enqueue(name);
        if (ItemListNames.IsListName(name))
        {
            (addedLists ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase)).Add(name[1..]);
        }

        if (string.Equals(name, DimensionValues.ConfigurationProperty, StringComparison.OrdinalIgnoreCase))
        {
            // A project that reads the configuration is evaluated once per entry of Configurations, so the definitions of the
            // list are relevant too. As for the framework, a configured Configuration makes the list not needed.
            Add(DimensionValues.ConfigurationsProperty);
        }

        if (string.Equals(name, DimensionValues.PlatformProperty, StringComparison.OrdinalIgnoreCase))
        {
            Add(DimensionValues.PlatformsProperty);
        }

        if (string.Equals(name, FrameworkProperty, StringComparison.OrdinalIgnoreCase))
        {
            // A project that reads the framework is evaluated once per entry of the list, so the definitions of the list are
            // relevant too. The relevance is computed with the configured names as the only global names, so the framework
            // is global here only when the configuration fixes it, and then the list is not needed.
            Add(FrameworksProperty);
        }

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

using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// Remembers the expansion of each wildcard of a run, keyed by the pattern and the set of excludes, so that a pattern shared
/// by many projects or imported files is walked once. Projects read in parallel share it, and each entry is made once.
/// </summary>
/// <param name="maxMatches">The cap passed to the expander.</param>
internal sealed class WildcardCache(int maxMatches)
{
    private readonly WildcardExpander expander = new(maxMatches);
    private readonly ConcurrentDictionary<string, Lazy<WildcardMatches>> entries = new(StringComparer.Ordinal);
    private readonly ConditionalWeakTable<string[], string> excludeKeysByArray = [];
    private readonly ConcurrentDictionary<string, string> excludeKeysByText = new(StringComparer.Ordinal);
    private int expansions;
    private int excludeKeys;
    private int excludeSets;

    /// <summary>
    /// Gets the number of patterns that the run expanded against the disk, one per key: a pattern shared by many projects is
    /// expanded once.
    /// </summary>
    public int Expansions => Volatile.Read(ref expansions);

    /// <summary>
    /// Gets the number of times that the run sorted and joined a set of excludes to make a key: once for each list of excludes,
    /// however many entries share the list.
    /// </summary>
    public int ExcludeKeys => Volatile.Read(ref excludeKeys);

    /// <summary>
    /// Gets the bounds on the folders that the walks visit: the default bounds unless set.
    /// </summary>
    public WalkBudget Budget
    {
        get
        {
            return expander.Budget;
        }

        init
        {
            expander = new WildcardExpander(maxMatches)
            {
                Budget = value
            };
        }
    }

    /// <summary>
    /// Gets the matches of a pattern for an exclude set, expanding the pattern on the first request.
    /// </summary>
    /// <param name="fullPattern">The pattern as a full path.</param>
    /// <param name="fullExcludes">The exclude patterns as full paths. Their order does not change the key.</param>
    /// <param name="allowance">What is left of the budget of the evaluation that asks, which the walk is charged to.</param>
    /// <returns>The matches, or a stopped result when the evaluation has spent its budget.</returns>
    public WildcardMatches Get(string fullPattern, IReadOnlyList<string> fullExcludes, WalkAllowance allowance)
    {
        if (allowance.IsSpent)
        {
            return allowance.Spent();
        }

        string key = KeyOf(fullPattern, fullExcludes);
        Lazy<WildcardMatches> entry = entries.GetOrAdd(
            key,
            _ => new Lazy<WildcardMatches>(
                () =>
                {
                    Interlocked.Increment(ref expansions);
                    return expander.Expand(fullPattern, fullExcludes);
                },
                LazyThreadSafetyMode.ExecutionAndPublication));
        return allowance.Charge(entry.Value);
    }

    private string KeyOf(string fullPattern, IReadOnlyList<string> fullExcludes)
    {
        // The set of excludes is named by a short number, so that a wildcard copied to many entries costs a short key each time.
        // An array of excludes is never changed once made, so its number is made once for each array, however many entries
        // share it. A path holds no NUL, so the key has one reading.
        if (fullExcludes.Count == 0)
        {
            return fullPattern;
        }

        string set = fullExcludes is string[] array
            ? excludeKeysByArray.GetValue(array, ExcludeKeyOf)
            : ExcludeKeyOf(fullExcludes);
        return fullPattern + "\0" + set;
    }

    private string ExcludeKeyOf(IReadOnlyList<string> fullExcludes)
    {
        Interlocked.Increment(ref excludeKeys);
        string text = string.Join('\n', fullExcludes.Order(StringComparer.Ordinal));
        return excludeKeysByText.GetOrAdd(text, _ => Interlocked.Increment(ref excludeSets).ToString(CultureInfo.InvariantCulture));
    }
}

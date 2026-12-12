namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// The remembered evaluations of one expression at one place. After a few different inputs the place is volatile: its inputs
/// differ from project to project, so it is evaluated each time and nothing more is kept.
/// </summary>
/// <param name="names">The distinct names that the expression can read.</param>
/// <param name="usesExists">True when the expression has an Exists condition, whose folder is then an input too.</param>
internal sealed class MemoSlot(string[] names, bool usesExists)
{
    private const int MaxEntries = 4;

    private readonly Lock gate = new();
    private MemoEntry[] entries = [];
    private bool isVolatile;

    /// <summary>
    /// Gets the distinct names that the expression can read.
    /// </summary>
    public string[] Names => names;

    /// <summary>
    /// Gets a value indicating whether the expression has an Exists condition.
    /// </summary>
    public bool UsesExists => usesExists;

    /// <summary>
    /// Gets a value indicating whether the place is no longer remembered.
    /// </summary>
    public bool IsVolatile => Volatile.Read(ref isVolatile);

    /// <summary>
    /// Makes the slot of an expression.
    /// </summary>
    /// <param name="node">A parsed condition or value.</param>
    /// <returns>The slot.</returns>
    public static MemoSlot For(object node)
    {
        List<string> read = [];
        bool exists = false;
        if (node is ConditionNode condition)
        {
            condition.AddReadNames(read);
            exists = UsesExistsIn(condition);
        }
        else if (node is Template template)
        {
            read.AddRange(template.ReadNames);
        }

        HashSet<string> distinct = new(StringComparer.OrdinalIgnoreCase);
        List<string> names = [];
        foreach (string name in read)
        {
            if (distinct.Add(name))
            {
                names.Add(name);
            }
        }

        return new MemoSlot([.. names], exists);
    }

    /// <summary>
    /// Finds an evaluation with the same inputs.
    /// </summary>
    /// <param name="inputs">The input values of the project.</param>
    /// <param name="existsDirectory">The folder that Exists resolves against, or null.</param>
    /// <param name="entry">The evaluation, when there is one.</param>
    /// <returns>True when an evaluation with the same inputs is remembered.</returns>
    public bool TryFind(ReadOnlySpan<ValueOutcome> inputs, string? existsDirectory, out MemoEntry entry)
    {
        foreach (MemoEntry candidate in Volatile.Read(ref entries))
        {
            if (string.Equals(candidate.ExistsDirectory, existsDirectory, StringComparison.Ordinal)
                && inputs.SequenceEqual(candidate.Inputs))
            {
                entry = candidate;
                return true;
            }
        }

        entry = null!;
        return false;
    }

    /// <summary>
    /// Remembers an evaluation, or makes the place volatile when it already holds the most evaluations it keeps.
    /// </summary>
    /// <param name="entry">The evaluation.</param>
    public void Add(MemoEntry entry)
    {
        lock (gate)
        {
            if (entries.Length >= MaxEntries)
            {
                Volatile.Write(ref isVolatile, true);
                return;
            }

            Volatile.Write(ref entries, [.. entries, entry]);
        }
    }

    private static bool UsesExistsIn(ConditionNode node)
    {
        return node switch
        {
            ExistsCondition => true,
            ConjunctionCondition conjunction => UsesExistsIn(conjunction.Left) || UsesExistsIn(conjunction.Right),
            DisjunctionCondition disjunction => UsesExistsIn(disjunction.Left) || UsesExistsIn(disjunction.Right),
            NegatedCondition negated => UsesExistsIn(negated.Operand),
            _ => false,
        };
    }
}

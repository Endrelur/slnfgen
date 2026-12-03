namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// A parsed condition with the names that it can read, so that an evaluation that the operating systems share can tell
/// whether the condition's inputs differ by system without listing them each time.
/// </summary>
/// <param name="node">The parsed condition.</param>
internal sealed class ParsedCondition(ConditionNode node)
{
    private string[]? reads;

    /// <summary>
    /// Gets the parsed condition.
    /// </summary>
    public ConditionNode Node => node;

    /// <summary>
    /// Gets the names that the condition can read, each once, worked out on the first request.
    /// </summary>
    public string[] Reads => Volatile.Read(ref reads) ?? MakeReads();

    private string[] MakeReads()
    {
        List<string> names = [];
        node.AddReadNames(names);
        string[] distinct = [.. names.Distinct(StringComparer.OrdinalIgnoreCase)];
        Volatile.Write(ref reads, distinct);
        return distinct;
    }
}

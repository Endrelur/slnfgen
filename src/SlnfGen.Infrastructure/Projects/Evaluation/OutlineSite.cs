namespace SlnfGen.Infrastructure.Projects.Evaluation;

/// <summary>
/// One statement of a file with the conditions of the groups, When branches and Choose elements around it in that file.
/// </summary>
/// <param name="Statement">The statement.</param>
/// <param name="Trail">The condition texts around the statement, outermost first. For a statement in a Choose, every When
/// condition of the Choose is in the trail, because each of them decides whether the branch runs.</param>
internal sealed record OutlineSite(Statement Statement, IReadOnlyList<string> Trail)
{
    private string[]? reads;

    /// <summary>
    /// Gets the names that the statement reads, with the conditions around it, worked out once.
    /// </summary>
    /// <param name="expressions">The parsed texts of the run.</param>
    /// <returns>The names. A name can appear more than once.</returns>
    public IReadOnlyList<string> ReadsIn(ExpressionCache expressions)
    {
        string[]? known = Volatile.Read(ref reads);
        if (known is not null)
        {
            return known;
        }

        List<string> names = [];
        SiteReads.Add(this, expressions, names);
        string[] made = [.. names];
        Volatile.Write(ref reads, made);
        return made;
    }
}
